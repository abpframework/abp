import { ABP, ConfigStateService, featuresFactory } from '@abp/ng.core';
import { SettingTabsService } from '@abp/ng.setting-management/config';
import { inject, provideAppInitializer } from '@angular/core';
import { eCmsKitAdminPolicyNames, eCmsKitAdminRouteNames } from '../enums';
import { CmsSettingsComponent } from '@abp/ng.cms-kit/admin';

export const CMS_KIT_ADMIN_SETTING_TAB_PROVIDERS = [
  provideAppInitializer(() => {
    configureSettingTabs();
  }),
];

export async function configureSettingTabs() {
  const settingTabs = inject(SettingTabsService);
  const configState = inject(ConfigStateService);
  const commentEnableFeature = 'CmsKit.CommentEnable';
  const tabsArray: ABP.Tab[] = [
    {
      name: eCmsKitAdminRouteNames.Cms,
      order: 100,
      requiredPolicy: eCmsKitAdminPolicyNames.CommentsSettingManagement,
      component: CmsSettingsComponent,
    },
  ];

  settingTabs.add(tabsArray);

  // The features are loaded after the app initializers run, so the tab is updated when they change.
  featuresFactory(configState, [commentEnableFeature]).subscribe(features =>
    settingTabs.patch(eCmsKitAdminRouteNames.Cms, {
      invisible: features[commentEnableFeature]?.toLowerCase() === 'false',
    }),
  );
}
