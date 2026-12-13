// API belgesinin giriş sayfası: e-posta / şifre → e-postaya gelen kod → /scalar/v1 (uçlar: ApiDocsLoginController)
(() => {
    const DOCS_URL = '/scalar/v1';
    const CHALLENGE_EXPIRED = 410;

    const byId = id => document.getElementById(id);
    const passwordForm = byId('passwordForm');
    const codeForm = byId('codeForm');
    const resendButton = byId('resend');

    let challengeId = null;
    let resendTimer = null;
    let isBusy = false;

    const showMessage = text => { byId('message').textContent = text; };

    async function post(action, body) {
        let response;
        try {
            response = await fetch(`/api-docs/${action}`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(body)
            });
        } catch {
            throw new Error('Sunucuya ulaşılamadı. Bağlantınızı kontrol edip yeniden deneyin.');
        }

        const result = await response.json().catch(() => null);
        if (response.ok)
            return result?.data;

        const error = new Error(result?.message || 'İşlem tamamlanamadı. Biraz sonra yeniden deneyin.');
        error.status = response.status;
        throw error;
    }

    /** İstek sürerken düğmeler pasiftir; hata mesajı gösterilir, süresi dolan girişte şifre adımına dönülür. */
    async function run(work) {
        if (isBusy)
            return;

        isBusy = true;
        showMessage('');
        const buttons = [...document.querySelectorAll('button[type="submit"]')];
        buttons.forEach(button => { button.disabled = true; });
        try {
            await work();
        } catch (error) {
            if (error.status === CHALLENGE_EXPIRED)
                showPasswordStep();
            showMessage(error.message);
        } finally {
            isBusy = false;
            buttons.forEach(button => { button.disabled = false; });
        }
    }

    function showPasswordStep() {
        clearInterval(resendTimer);
        challengeId = null;
        codeForm.hidden = true;
        passwordForm.hidden = false;
        byId('password').value = '';
        byId('password').focus();
    }

    function showCodeStep(challenge) {
        challengeId = challenge.challengeId;
        byId('maskedEmail').textContent = challenge.maskedEmail;
        byId('code').value = '';
        passwordForm.hidden = true;
        codeForm.hidden = false;
        byId('code').focus();
        startResendCountdown(challenge.resendAfterSeconds);
    }

    function startResendCountdown(seconds) {
        clearInterval(resendTimer);
        const availableAt = Date.now() + seconds * 1000;
        const update = () => {
            const left = Math.ceil((availableAt - Date.now()) / 1000);
            resendButton.disabled = left > 0;
            resendButton.textContent = left > 0 ? `Yeni kod gönder (${left})` : 'Yeni kod gönder';
            if (left <= 0)
                clearInterval(resendTimer);
        };
        resendTimer = setInterval(update, 1000);
        update();
    }

    passwordForm.addEventListener('submit', event => {
        event.preventDefault();
        run(async () => showCodeStep(await post('login', {
            email: byId('email').value.trim(),
            password: byId('password').value
        })));
    });

    codeForm.addEventListener('submit', event => {
        event.preventDefault();
        run(async () => {
            await post('verify', { challengeId, code: byId('code').value.trim() });
            location.replace(DOCS_URL);
        });
    });

    resendButton.addEventListener('click', () => run(async () => showCodeStep(await post('resend', { challengeId }))));
    byId('back').addEventListener('click', () => { showMessage(''); showPasswordStep(); });
})();
