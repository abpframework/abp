import { ProfileDto, ProfileService } from '@abp/ng.account.core/proxy';
import {
  ButtonComponent,
  Confirmation,
  ConfirmationService,
  ToasterService,
} from '@abp/ng.theme.shared';
import {
  Component,
  DestroyRef,
  inject,
  Injector,
  OnInit,
  signal,
  ChangeDetectionStrategy,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule, UntypedFormBuilder, UntypedFormGroup } from '@angular/forms';
import { NgxValidateCoreModule } from '@ngx-validate/core';
import { finalize, filter } from 'rxjs/operators';
import { Account } from '../../models/account';
import { ManageProfileStateService } from '../../services/manage-profile.state.service';
import { AuthService, ConfigStateService, LocalizationPipe } from '@abp/ng.core';
import { RE_LOGIN_CONFIRMATION_TOKEN } from '../../tokens';
import {
  ExtensibleFormComponent,
  EXTENSIONS_IDENTIFIER,
  FormPropData,
  generateFormFromProps,
} from '@abp/ng.components/extensible';
import { eAccountComponents } from '../../enums';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  selector: 'abp-personal-settings-form',
  templateUrl: './personal-settings.component.html',
  exportAs: 'abpPersonalSettingsForm',
  providers: [
    {
      provide: EXTENSIONS_IDENTIFIER,
      useValue: eAccountComponents.PersonalSettings,
    },
  ],
  imports: [
    ReactiveFormsModule,
    ExtensibleFormComponent,
    NgxValidateCoreModule,
    ButtonComponent,
    LocalizationPipe,
  ],
})
export class PersonalSettingsComponent
  implements
    OnInit,
    Account.PersonalSettingsComponentInputs,
    Account.PersonalSettingsComponentOutputs
{
  private readonly fb = inject(UntypedFormBuilder);
  protected readonly toasterService = inject(ToasterService);
  protected readonly profileService = inject(ProfileService);
  protected readonly manageProfileState = inject(ManageProfileStateService);
  protected readonly authService = inject(AuthService);
  protected readonly confirmationService = inject(ConfirmationService);
  protected readonly configState = inject(ConfigStateService);
  protected readonly isPersonalSettingsChangedConfirmationActive = inject(
    RE_LOGIN_CONFIRMATION_TOKEN,
  );
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);

  selected?: ProfileDto;

  form!: UntypedFormGroup;

  readonly inProgress = signal(false);

  readonly isCurrentPasswordRequired = signal(false);

  private originalEmail?: string;

  buildForm() {
    this.selected = this.manageProfileState.getProfile();
    if (!this.selected) {
      return;
    }
    const data = new FormPropData(this.injector, this.selected);
    this.form = generateFormFromProps(data);
    this.originalEmail = this.selected.email;

    const requirePasswordToChangeEmail =
      this.selected.hasPassword &&
      this.isTrueSetting('Abp.Identity.User.IsEmailUpdateEnabled') &&
      this.isTrueSetting('Abp.Account.RequirePasswordToChangeEmail');
    const emailControl = this.form.get('email');
    if (!requirePasswordToChangeEmail || !emailControl) {
      return;
    }

    this.form.addControl('currentPassword', this.fb.control(''));
    emailControl.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.updateCurrentPasswordVisibility());
  }

  private isTrueSetting(name: string) {
    return this.configState.getSetting(name)?.toLowerCase() === 'true';
  }

  private updateCurrentPasswordVisibility() {
    const email = (this.form.get('email')?.value || '').toLowerCase();
    this.isCurrentPasswordRequired.set(
      !!this.form.get('currentPassword') && email !== (this.originalEmail || '').toLowerCase(),
    );
  }

  ngOnInit(): void {
    this.buildForm();
  }

  submit() {
    if (this.form.invalid) return;
    const isLogOutConfirmMessageVisible = this.isLogoutConfirmMessageActive();
    const isRefreshTokenExists = this.authService.getRefreshToken();
    this.inProgress.set(true);
    const { currentPassword, ...profile } = this.form.value;
    this.profileService
      .update(this.isCurrentPasswordRequired() ? { ...profile, currentPassword } : profile)
      .pipe(finalize(() => this.inProgress.set(false)))
      .subscribe(profile => {
        this.manageProfileState.setProfile(profile);
        this.originalEmail = profile.email;
        this.form.get('currentPassword')?.reset('');
        this.updateCurrentPasswordVisibility();
        this.configState.refreshAppState();
        this.toasterService.success('AbpAccount::PersonalSettingsSaved', '', { life: 5000 });

        if (isRefreshTokenExists) {
          return this.authService.refreshToken();
        }

        if (isLogOutConfirmMessageVisible) {
          this.showLogoutConfirmMessage();
        }
      });
  }

  logoutConfirmation = () => {
    this.authService.logout().subscribe();
  };

  private isLogoutConfirmMessageActive() {
    return this.isPersonalSettingsChangedConfirmationActive;
  }

  private showLogoutConfirmMessage() {
    this.confirmationService
      .info(
        'AbpAccount::PersonalSettingsChangedConfirmationModalDescription',
        'AbpAccount::PersonalSettingsChangedConfirmationModalTitle',
      )
      .pipe(filter(status => status === Confirmation.Status.confirm))
      .subscribe(this.logoutConfirmation);
  }
}
