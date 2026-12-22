(function ($) {
    $(".password-visibility-button").click(function (e) {
        let button = $(this);
        let passwordInput = button.parent().find("input");
        if (!passwordInput) {
            return;
        }

        let isRevealing = passwordInput.attr("type") === "password";
        passwordInput.attr("type", isRevealing ? "text" : "password");
        button.attr("aria-pressed", isRevealing);

        let icon = button.find("i");
        if (icon) {
            icon.toggleClass("fa-eye-slash").toggleClass("fa-eye");
        }
    });

    $(function () {
        var l = abp.localization.getResource("AbpAccount");
        $('#ChangePasswordForm').submit(function (e) {
            e.preventDefault();

            if (!$('#ChangePasswordForm').valid()) {
                return false;
            }

            var input = $('#ChangePasswordForm').serializeFormToObject();

            if (
                input.newPassword != input.newPasswordConfirm ||
                input.newPassword == ''
            ) {
                abp.message.error(l('NewPasswordConfirmFailed'));
                return;
            }

            if (input.currentPassword && input.currentPassword == '') {
                return;
            }

            if (input.currentPassword == input.newPassword) {
                abp.message.error(l('NewPasswordSameAsOld'));
                return;
            }

            volo.abp.account.profile.changePassword(input).then(function (result) {
                if ($('#ChangePasswordForm #CurrentPassword').length === 0) {
                    location.reload();
                    return;
                }
                abp.message.success(l('PasswordChanged'));
                abp.event.trigger('passwordChanged');
                $('#ChangePasswordForm').trigger("reset");
            });
        });
    });
})(jQuery);
