import { ProfileService } from '@abp/ng.account.core/proxy';
import { ButtonComponent, getPasswordValidators, ToasterService } from '@abp/ng.theme.shared';
import {
  Component,
  Injector,
  OnInit,
  inject,
  signal,
  ChangeDetectionStrategy,
} from '@angular/core';
import {
  ReactiveFormsModule,
  UntypedFormBuilder,
  UntypedFormControl,
  UntypedFormGroup,
  Validators,
} from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { Account } from '../../models';
import { ManageProfileStateService } from '../../services';
import { comparePasswords, NgxValidateCoreModule, Validation } from '@ngx-validate/core';
import { AutofocusDirective, LocalizationPipe } from '@abp/ng.core';
const { required } = Validators;

const PASSWORD_FIELDS = ['newPassword', 'repeatNewPassword'];

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  selector: 'abp-change-password-form',
  templateUrl: './change-password.component.html',
  exportAs: 'abpChangePasswordForm',
  imports: [
    ReactiveFormsModule,
    LocalizationPipe,
    ButtonComponent,
    NgxValidateCoreModule,
    AutofocusDirective,
  ],
})
export class ChangePasswordComponent
  implements OnInit, Account.ChangePasswordComponentInputs, Account.ChangePasswordComponentOutputs
{
  private fb = inject(UntypedFormBuilder);
  private injector = inject(Injector);
  private toasterService = inject(ToasterService);
  private profileService = inject(ProfileService);
  private manageProfileState = inject(ManageProfileStateService);

  form!: UntypedFormGroup;

  readonly inProgress = signal(false);
  readonly hideCurrentPassword = signal(false);

  mapErrorsFn: Validation.MapErrorsFn = (errors, groupErrors, control) => {
    if (PASSWORD_FIELDS.indexOf(String(control?.name)) < 0) return errors;

    return errors.concat(groupErrors.filter(({ key }) => key === 'passwordMismatch'));
  };

  ngOnInit(): void {
    this.hideCurrentPassword.set(!this.manageProfileState.getProfile()?.hasPassword);

    const passwordValidations = getPasswordValidators(this.injector);

    this.form = this.fb.group(
      {
        password: ['', required],
        newPassword: [
          '',
          {
            validators: [required, ...passwordValidations],
          },
        ],
        repeatNewPassword: [
          '',
          {
            validators: [required, ...passwordValidations],
          },
        ],
      },
      {
        validators: [comparePasswords(PASSWORD_FIELDS)],
      },
    );

    if (this.hideCurrentPassword()) this.form.removeControl('password');
  }

  onSubmit() {
    if (this.form.invalid) return;
    this.inProgress.set(true);
    this.profileService
      .changePassword({
        ...(!this.hideCurrentPassword() && { currentPassword: this.form.get('password')?.value }),
        newPassword: this.form.get('newPassword')?.value,
      })
      .pipe(finalize(() => this.inProgress.set(false)))
      .subscribe({
        next: () => {
          this.form.reset();
          this.toasterService.success('AbpAccount::PasswordChangedMessage', '', {
            life: 5000,
          });

          if (this.hideCurrentPassword()) {
            this.manageProfileState.setProfile({
              ...this.manageProfileState.getProfile(),
              hasPassword: true,
            });
            this.hideCurrentPassword.set(false);
            this.form.addControl('password', new UntypedFormControl('', [required]));
          }
        },
        error: err => {
          this.toasterService.error(err.error?.error?.message || 'AbpAccount::DefaultErrorMessage');
        },
      });
  }
}
