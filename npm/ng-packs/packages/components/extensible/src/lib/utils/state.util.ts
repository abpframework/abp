import {
  ABP,
  ApplicationLocalizationConfigurationDto,
  ConfigStateService,
  ExtensionEnumDto,
  ExtensionPropertyUiLookupDto,
  ObjectExtensionsDto,
} from '@abp/ng.core';
import { Injector } from '@angular/core';
import { Observable, pipe, zip } from 'rxjs';
import { filter, map, switchMap, take } from 'rxjs/operators';
import { ePropType } from '../enums/props.enum';
import { EntityProp, EntityPropList } from '../models/entity-props';
import { FormProp, FormPropList } from '../models/form-props';
import { ObjectExtensions } from '../models/object-extensions';
import { PropCallback } from '../models/props';
import { createEnum, createEnumOptions, createEnumValueResolver } from './enum.util';
import { createDisplayNameLocalizationPipeKeyGenerator } from './localization.util';
import { checkPolicies, createExtraPropertyValueResolver } from './props.util';
import {
  createTypeaheadDisplayNameGenerator,
  createTypeaheadOptions,
  getTypeaheadType,
  hasTypeaheadTextSuffix,
  isTypeaheadTextProperty,
  removeTypeaheadTextSuffix,
} from './typeahead.util';
import { getValidatorsFromProperty } from './validation.util';

function selectObjectExtensions(configState: ConfigStateService): Observable<ObjectExtensionsDto> {
  return configState.getOne$('objectExtensions');
}

function selectLocalization(
  configState: ConfigStateService,
): Observable<ApplicationLocalizationConfigurationDto> {
  return configState.getOne$('localization');
}

function selectEnums(
  configState: ConfigStateService,
): Observable<Record<string, ExtensionEnumDto>> {
  return selectObjectExtensions(configState).pipe(
    map((extensions: ObjectExtensionsDto) =>
      Object.keys(extensions.enums).reduce(
        (acc, key) => {
          const { fields, localizationResource } = extensions.enums[key];
          acc[key] = {
            fields,
            localizationResource,
            transformed: createEnum(fields),
          };
          return acc;
        },
        {} as Record<string, ObjectExtensions.ExtensionEnumDto>,
      ),
    ),
  );
}

export function getObjectExtensionEntitiesFromStore(injector: Injector, moduleKey: string) {
  const configState = injector.get(ConfigStateService);
  return selectObjectExtensions(configState).pipe(
    map(extensions => {
      if (!extensions) return null;

      return (extensions.modules[moduleKey] || ({} as ObjectExtensions.ModuleExtensionDto))
        .entities;
    }),
    map(entities => (isUndefined(entities) ? ({} as any) : entities)),
    filter<ObjectExtensions.EntityExtensions>(Boolean),
    take(1),
  );
}

export function mapEntitiesToContributors<T = any>(injector: Injector, resource: string) {
  const configState = injector.get(ConfigStateService);
  return pipe(
    switchMap((entities: any) =>
      zip(selectLocalization(configState), selectEnums(configState)).pipe(
        map(([localization, enums]) => {
          const generateDisplayName = createDisplayNameLocalizationPipeKeyGenerator(localization);

          return Object.keys(entities).reduce(
            (acc, key: keyof ObjectExtensions.EntityExtensions) => {
              acc.prop[key] = [];
              acc.createForm[key] = [];
              acc.editForm[key] = [];

              const entity: ObjectExtensions.EntityExtensionDto = entities[key];
              if (!entity) {
                return acc;
              }

              if (!entity.properties) {
                return acc;
              }

              // The policies are checked on a copy, so the shared object extensions of the configuration are not changed.
              const properties = { ...entity.properties };

              checkPolicies(injector, properties);

              const mapPropertiesToContributors = createPropertiesToContributorsMapper<T>(
                generateDisplayName,
                resource,
                enums,
              );

              return mapPropertiesToContributors(properties, acc, key);
            },
            {
              prop: {},
              createForm: {},
              editForm: {},
            } as ObjectExtensions.PropContributors,
          );
        }),
      ),
    ),
    take(1),
  );
}

function createPropertiesToContributorsMapper<T = any>(
  generateDisplayName: ObjectExtensions.DisplayNameGeneratorFn,
  resource: string,
  enums: Record<string, ObjectExtensions.ExtensionEnumDto>,
) {
  return (
    properties: ObjectExtensions.EntityExtensionProperties,
    contributors: ObjectExtensions.PropContributors<T>,
    key: string,
  ) => {
    const isExtra = true;
    const generateTypeaheadDisplayName = createTypeaheadDisplayNameGenerator(
      generateDisplayName,
      properties,
    );

    Object.keys(properties).forEach((name: string) => {
      const property = properties[name];
      const propName = name;
      const lookup = property.ui.lookup || ({} as ExtensionPropertyUiLookupDto);
      const isTypeaheadText = isTypeaheadTextProperty(name, properties);
      const isStandaloneTextProperty = hasTypeaheadTextSuffix(name) && !isTypeaheadText;
      const type =
        (isStandaloneTextProperty && !lookup.url ? undefined : getTypeaheadType(lookup, name)) ||
        getTypeFromProperty(property);
      const generateDN = isTypeaheadText ? generateTypeaheadDisplayName : generateDisplayName;
      const displayName = generateDN(property.displayName, { name, resource });

      const isAvailableOnGet =
        property.api?.onGet?.isAvailable !== false &&
        (!isTypeaheadText ||
          properties[removeTypeaheadTextSuffix(name)].api?.onGet?.isAvailable !== false);

      if (property.ui.onTable.isVisible && isAvailableOnGet) {
        const sortable = Boolean(property.ui.onTable.isSortable);
        const columnWidth = type === ePropType.Boolean ? 150 : 250;
        const valueResolver: PropCallback<T, Observable<any>> = type === ePropType.Enum &&
        property.type
          ? createEnumValueResolver(property.type, enums[property.type], propName)
          : createExtraPropertyValueResolver<T>(propName);

        const entityProp = new EntityProp<T>({
          type,
          name: propName,
          displayName,
          sortable,
          columnWidth,
          valueResolver,
          isExtra,
        });

        const contributor = (propList: EntityPropList<T>) => propList.addTail(entityProp);
        contributors.prop[key].push(contributor);
      }

      const isOnCreateForm = property.ui.onCreateForm.isVisible;
      const isOnEditForm = property.ui.onEditForm.isVisible;

      if (isOnCreateForm || isOnEditForm) {
        const defaultValue = property.defaultValue;
        const formText = property.formText;
        const validators = () => getValidatorsFromProperty(property);
        let options: PropCallback<any, Observable<ABP.Option<any>[]>> | undefined;
        if (type === ePropType.Enum)
          options = createEnumOptions(propName, enums[property.type || '']);
        else if (type === ePropType.Typeahead) options = createTypeaheadOptions(lookup);

        const formProp = new FormProp({
          type,
          name: propName,
          displayName,
          options,
          defaultValue,
          validators,
          isExtra,
          formText,
        });

        const formContributor = (propList: FormPropList<T>) => propList.addTail(formProp);

        if (isOnCreateForm) contributors.createForm[key].push(formContributor);
        if (isOnEditForm) contributors.editForm[key].push(formContributor);
      }
    });

    return contributors;
  };
}

function getTypeFromProperty(property: ObjectExtensions.ExtensionPropertyDto): ePropType {
  return property?.typeSimple?.replace(/\?$/, '') as string as ePropType;
}

function isUndefined(obj: any): obj is undefined {
  return typeof obj === 'undefined';
}
