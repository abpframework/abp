(function ($) {
    $(function () {
        var l = abp.localization.getResource("AbpAccount");
        var $email = $('#PersonalSettingsForm #Email');
        var $currentPassword = $('#PersonalSettingsCurrentPassword');
        var originalEmail = $email.val();

        function toggleCurrentPassword() {
            var isEmailChanged = ($email.val() || '').toLowerCase() !== (originalEmail || '').toLowerCase();
            $('#PersonalSettingsCurrentPasswordContainer').toggleClass('d-none', !isEmailChanged);
        }

        $email.on('input', toggleCurrentPassword);

        $('#PersonalSettingsForm').submit(function (e) {
            e.preventDefault();

            if (!$('#PersonalSettingsForm').valid()) {
                return false;
            }

            var input = $('#PersonalSettingsForm').serializeFormToObject(false);
            if ($('#PersonalSettingsCurrentPasswordContainer').hasClass('d-none')) {
                delete input.CurrentPassword;
            }

            volo.abp.account.profile.update(input).then(function (result) {
                abp.notify.success(l('PersonalSettingsSaved'));
                originalEmail = result.email;
                $currentPassword.val('');
                toggleCurrentPassword();
                updateConcurrencyStamp();
            });
        });
    });

    abp.event.on('passwordChanged', updateConcurrencyStamp);
    
    function updateConcurrencyStamp(){
        volo.abp.account.profile.get().then(function(profile){
            $("#ConcurrencyStamp").val(profile.concurrencyStamp);
        });
    }
})(jQuery);
