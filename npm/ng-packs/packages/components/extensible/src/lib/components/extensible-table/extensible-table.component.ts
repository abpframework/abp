import {
  afterNextRender,
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  Injector,
  LOCALE_ID,
  OnDestroy,
  PLATFORM_ID,
  signal,
  TemplateRef,
  TrackByFunction,
  input,
  effect,
  output,
  contentChild,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AsyncPipe, isPlatformBrowser, NgComponentOutlet, NgTemplateOutlet } from '@angular/common';

import {
  Observable,
  map,
  Subject,
  debounceTime,
  distinctUntilChanged,
  combineLatest,
  of,
} from 'rxjs';

import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import {
  NgxDatatableModule,
  SelectionType,
  DatatableComponent,
  ScrollEvent,
} from '@swimlane/ngx-datatable';

import {
  ABP,
  ConfigStateService,
  escapeHtmlChars,
  ListService,
  LocalizationPipe,
  LocalizationService,
  PermissionDirective,
  PermissionService,
  TimezoneService,
  UtcToLocalPipe,
} from '@abp/ng.core';
import {
  AbpVisibleDirective,
  NgxDatatableDefaultDirective,
  NgxDatatableListDirective,
} from '@abp/ng.theme.shared';

import { ePropType } from '../../enums/props.enum';
import {
  isLocalizableTextValueResolver,
  isTextValueResolver,
  localizeTextValue,
} from '../../utils/text-value-resolver.util';
import { EntityActionList } from '../../models/entity-actions';
import { EntityProp, EntityPropList } from '../../models/entity-props';
import { ReadonlyPropData } from '../../models/props';
import { ExtensionsService } from '../../services/extensions.service';
import {
  ENTITY_PROP_TYPE_CLASSES,
  EXTENSIONS_IDENTIFIER,
  PROP_DATA_STREAM,
  ROW_RECORD,
} from '../../tokens/extensions.token';
import { GridActionsComponent } from '../grid-actions/grid-actions.component';
import { ExtensibleTableRowDetailComponent } from './extensible-table-row-detail';
import { RowDetailContext } from '../../models/row-detail';

const DEFAULT_ACTIONS_COLUMN_WIDTH = 150;

@Component({
  exportAs: 'abpExtensibleTable',
  selector: 'abp-extensible-table',
  imports: [
    AbpVisibleDirective,
    NgxDatatableModule,
    GridActionsComponent,
    NgbTooltip,
    NgxDatatableDefaultDirective,
    NgxDatatableListDirective,
    PermissionDirective,
    LocalizationPipe,
    UtcToLocalPipe,
    AsyncPipe,
    NgTemplateOutlet,
    NgComponentOutlet,
  ],
  templateUrl: './extensible-table.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: [
    `
      :host ::ng-deep .ngx-datatable.material .datatable-body .datatable-row-detail {
        background: none;
        padding: 0;
      }
    `,
  ],
})
export class ExtensibleTableComponent<R = any> implements AfterViewInit, OnDestroy {
  readonly #injector = inject(Injector);
  readonly #destroyRef = inject(DestroyRef);
  readonly getInjected = this.#injector.get.bind(this.#injector);
  protected readonly locale = inject(LOCALE_ID);
  protected readonly config = inject(ConfigStateService);
  protected readonly localizationService = inject(LocalizationService);
  protected readonly timeZoneService = inject(TimezoneService);
  protected readonly entityPropTypeClasses = inject(ENTITY_PROP_TYPE_CLASSES);
  protected readonly permissionService = inject(PermissionService);
  private platformId = inject(PLATFORM_ID);
  protected isBrowser = isPlatformBrowser(this.platformId);

  // Input signals
  readonly actionsTextInput = input<string | undefined>(undefined, { alias: 'actionsText' });
  readonly dataInput = input<R[]>([], { alias: 'data' });
  readonly list = input.required<ListService>();
  readonly recordsTotal = input.required<number>();
  readonly actionsColumnWidthInput = input<number | undefined>(undefined, {
    alias: 'actionsColumnWidth',
  });
  readonly actionsTemplate = input<TemplateRef<any> | undefined>(undefined);
  readonly selectable = input(false);
  readonly selectionTypeInput = input<SelectionType | keyof typeof SelectionType>(
    SelectionType.multiClick,
    {
      alias: 'selectionType',
    },
  );
  readonly selected = input<any[]>([]);
  readonly infiniteScroll = input(false);
  readonly isLoading = input(false);
  readonly scrollThreshold = input(10);
  readonly tableHeight = input<number | undefined>(undefined);
  readonly rowDetailTemplate = input<TemplateRef<RowDetailContext<R>> | undefined>(undefined);
  readonly rowDetailHeight = input<string | number>('100%');

  // Output signals
  readonly tableActivate = output<any>();
  readonly selectionChange = output<any[]>();
  readonly loadMore = output<void>();
  readonly rowDetailToggle = output<R>();

  // Internal signals
  protected readonly _data = signal<R[]>([]);
  protected readonly _actionsColumnWidth = signal<number | undefined>(DEFAULT_ACTIONS_COLUMN_WIDTH);

  readonly rowDetailComponent = contentChild(ExtensibleTableRowDetailComponent);

  readonly table = viewChild.required<DatatableComponent>('table');

  // Computed values
  protected readonly actionsText = computed(() => {
    return this.actionsTextInput() ?? (this.actionList.length >= 1 ? 'AbpUi::Actions' : '');
  });

  protected readonly selectionType = computed(() => {
    const value = this.selectionTypeInput();
    return typeof value === 'string' ? SelectionType[value as keyof typeof SelectionType] : value;
  });

  protected get data(): R[] {
    return this._data();
  }

  protected set data(value: R[]) {
    this._data.set(value);
  }

  protected get effectiveRowDetailTemplate(): TemplateRef<RowDetailContext<R>> | undefined {
    return this.rowDetailComponent()?.template() ?? this.rowDetailTemplate();
  }

  protected get effectiveRowDetailHeight(): string | number {
    return this.rowDetailComponent()?.rowHeight() ?? this.rowDetailHeight();
  }

  protected readonly effectiveRowDetailRowHeight = computed(
    (): number | ((row?: R, index?: number) => number) | undefined => {
      const height = this.effectiveRowDetailHeight;

      if (typeof height === 'number') {
        return height as number;
      }

      if (typeof height === 'function') {
        return height as (row?: R, index?: number) => number;
      }

      if (typeof height === 'string' && !height.endsWith('%')) {
        const parsed = Number.parseInt(height, 10);
        return Number.isNaN(parsed) ? undefined : parsed;
      }

      return undefined;
    },
  );

  private horizontalScrollOffset = 0;

  private hasPendingHorizontalScrollOffset = false;

  hasAtLeastOnePermittedAction: boolean;

  readonly propList: EntityPropList<R>;

  readonly actionList: EntityActionList<R>;

  readonly trackByFn: TrackByFunction<EntityProp<R>> = (_, item) => item.name;

  // Infinite scroll: debounced load more subject
  private readonly loadMoreSubject = new Subject<void>();
  private readonly loadMoreSubscription = this.loadMoreSubject
    .pipe(debounceTime(100), distinctUntilChanged())
    .subscribe(() => this.triggerLoadMore());

  readonly columnWidths = computed(() => {
    return this.propList.toArray().map(prop => prop.columnWidth);
  });

  constructor() {
    const extensions = this.#injector.get(ExtensionsService);
    const name = this.#injector.get(EXTENSIONS_IDENTIFIER);
    this.propList = extensions.entityProps.get(name).props;
    this.actionList = extensions['entityActions'].get(name)
      .actions as unknown as EntityActionList<R>;

    this.hasAtLeastOnePermittedAction =
      this.permissionService.filterItemsByPolicy(
        this.actionList.toArray().map(action => ({ requiredPolicy: action.permission })),
      ).length > 0;

    // Watch actionsColumnWidth input
    effect(() => {
      const width = this.actionsColumnWidthInput();
      this._actionsColumnWidth.set(width ? Number(width) : undefined);
    });

    // Watch data input changes
    effect(() => {
      const dataValue = this.dataInput();
      if (!dataValue) return;

      if (dataValue.length < 1) {
        this.list().totalCount = this.recordsTotal();
      }

      this._data.set(dataValue.map((record, index) => this.prepareRecord(record, index)));
      this.restoreHorizontalScrollOffset();
    });
  }

  private prepareRecord(record: any, index: number): any {
    this.propList.forEach(prop => {
      const propData = { getInjected: this.getInjected, record, index } as ReadonlyPropData;
      const value = this.getContent(prop.value, propData);

      const propKey = `_${prop.value.name}`;
      const isPlainText = this.isPlainText(prop.value);
      record[propKey] = {
        visible: prop.value.visible(propData),
        value: isPlainText ? this.getPlainTextContent(prop.value, value) : value,
        isPlainText,
      };
      if (prop.value.component) {
        record[propKey].injector = Injector.create({
          providers: [
            {
              provide: PROP_DATA_STREAM,
              useValue: value,
            },
            {
              provide: ROW_RECORD,
              useValue: record,
            },
          ],
          parent: this.#injector,
        });
        record[propKey].component = prop.value.component;
      }
    });

    return record;
  }

  private getIcon(value: boolean) {
    return value
      ? '<div class="text-success"><i class="fa fa-check" aria-hidden="true"></i></div>'
      : '<div class="text-danger"><i class="fa fa-times" aria-hidden="true"></i></div>';
  }

  private getEnum(rowValue: any, list: Array<ABP.Option<any>>) {
    if (!list || list.length < 1) return rowValue;
    const { key } = list.find(({ value }) => value === rowValue) || {};
    return key;
  }

  private isPlainText(prop: EntityProp<R>): boolean {
    // The values produced by the framework resolvers are final texts: default cells escape them
    // instead of rendering them as HTML or localizing them. Custom value resolvers may return HTML,
    // and custom components receive the raw value.
    return prop.type !== ePropType.Boolean && isTextValueResolver(prop.valueResolver);
  }

  private getPlainTextContent(prop: EntityProp<R>, content: Observable<any>): Observable<string> {
    if (!isLocalizableTextValueResolver(prop.valueResolver)) {
      return content.pipe(map(value => escapeHtmlChars(value ?? '')));
    }

    const resourceName = this.config.getOne('localization')?.defaultResourceName;
    const texts = resourceName
      ? this.localizationService.getResource$(resourceName)
      : of(undefined);

    return combineLatest([content, texts]).pipe(
      map(([value, resourceTexts]) =>
        escapeHtmlChars(localizeTextValue(value, resourceTexts) ?? ''),
      ),
    );
  }

  getContent(prop: EntityProp<R>, data: ReadonlyPropData): Observable<string> {
    return prop.valueResolver(data).pipe(
      map(value => {
        switch (prop.type) {
          case ePropType.Boolean:
            return prop.isExtra && (value === undefined || value === null)
              ? ''
              : this.getIcon(value);
          case ePropType.Enum:
            return this.getEnum(value, prop.enumList || []);
          default:
            return value;
          // More types can be handled in the future
        }
      }),
    );
  }

  isVisibleActions(rowData: any): boolean {
    const actions = this.actionList.toArray();
    const visibleActions = actions.filter(action => {
      const { visible, permission } = action;

      let isVisible = true;
      let hasPermission = true;

      if (visible) {
        isVisible = visible({ record: rowData, getInjected: this.getInjected });
      }

      if (permission) {
        hasPermission = this.permissionService.getGrantedPolicy(permission);
      }

      return isVisible && hasPermission;
    });

    return visibleActions.length > 0;
  }

  onSelect(selected: any[] = []) {
    const selectedValue = this.selected();
    selectedValue.splice(0, selectedValue.length);
    selectedValue.push(...selected);
    this.selectionChange.emit(selected);
  }

  onScroll(scrollEvent: ScrollEvent): void {
    if (!this.shouldHandleScroll()) {
      return;
    }

    const table = this.table();
    const viewportHeight = table.bodyHeight();
    const scroller = table.element.querySelector('datatable-scroller');
    const scrollHeight = scroller?.scrollHeight ?? 0;

    if (!scroller || scrollHeight <= 0) {
      return;
    }

    if (scrollEvent.offsetY + viewportHeight >= scrollHeight - this.scrollThreshold()) {
      this.loadMoreSubject.next();
    }
  }

  private shouldHandleScroll(): boolean {
    return this.infiniteScroll() && !this.isLoading();
  }

  private triggerLoadMore(): void {
    this.loadMore.emit();
  }

  getTableHeight() {
    if (!this.infiniteScroll()) return 'auto';

    const tableHeight = this.tableHeight();
    return tableHeight ? `${tableHeight}px` : 'auto';
  }

  toggleExpandRow(row: R): void {
    const table = this.table();
    if (table && table.rowDetail) {
      table.rowDetail.toggleExpandRow(row);
    }
    this.rowDetailToggle.emit(row);
  }

  ngAfterViewInit(): void {
    if (!this.infiniteScroll()) {
      this.list()
        ?.requestStatus$?.pipe(takeUntilDestroyed(this.#destroyRef))
        .subscribe(status => {
          if (status === 'loading') {
            this.rememberHorizontalScrollOffset();
            this._data.set([]);
            return;
          }

          // A failed request never reaches the data input, restore from here instead
          if (status === 'error') {
            this.restoreHorizontalScrollOffset();
          }
        });
    }
  }

  private getBodyElement(): HTMLElement | null {
    if (!this.isBrowser) {
      return null;
    }

    return this.table()?.element?.querySelector('datatable-body') ?? null;
  }

  // The element carrying the column width is gone while loading without rows, so the browser
  // resets the horizontal scroll position and the header keeps the offset it had before
  private rememberHorizontalScrollOffset(): void {
    const body = this.getBodyElement();
    this.hasPendingHorizontalScrollOffset = true;

    // Not scrollable while a previous request is still in flight, keep the offset taken back then
    if (body && body.scrollWidth > body.clientWidth) {
      this.horizontalScrollOffset = body.scrollLeft;
    }
  }

  private restoreHorizontalScrollOffset(): void {
    if (!this.hasPendingHorizontalScrollOffset) {
      return;
    }

    this.hasPendingHorizontalScrollOffset = false;

    afterNextRender(
      () => {
        const body = this.getBodyElement();

        if (!body) {
          return;
        }

        body.scrollLeft = this.horizontalScrollOffset;

        // The header only follows a scroll event, scrolling to the same position does not raise one
        body.dispatchEvent(new Event('scroll'));
      },
      { injector: this.#injector },
    );
  }

  ngOnDestroy(): void {
    this.loadMoreSubscription.unsubscribe();
  }
}
