(() => {
    const toggle = document.querySelector("[data-auth-toggle]");
    if (!toggle) return;

    const tabs = Array.from(toggle.querySelectorAll("[data-auth-tab]"));
    const panels = Array.from(document.querySelectorAll("[data-auth-panel]"));

    function setActiveTab(targetName) {
        toggle.setAttribute("data-active", targetName);

        tabs.forEach((tab) => {
            const isActive = tab.getAttribute("data-auth-tab") === targetName;
            tab.classList.toggle("is-active", isActive);
            tab.setAttribute("aria-selected", String(isActive));
            tab.setAttribute("tabindex", isActive ? "0" : "-1");
        });

        panels.forEach((panel) => {
            const isActive = panel.getAttribute("data-auth-panel") === targetName;
            panel.hidden = !isActive;
        });
    }

    tabs.forEach((tab, index) => {
        tab.addEventListener("click", () => {
            const target = tab.getAttribute("data-auth-tab");
            if (target) setActiveTab(target);
        });

        tab.addEventListener("keydown", (event) => {
            if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
            event.preventDefault();
            const nextIndex = (index + (event.key === "ArrowRight" ? 1 : -1) + tabs.length) % tabs.length;
            const nextTab = tabs[nextIndex];
            const target = nextTab.getAttribute("data-auth-tab");
            if (target) {
                setActiveTab(target);
                nextTab.focus();
            }
        });
    });
})();

(() => {
    const emailStep = document.querySelector('[data-auth-step="email"]');
    const otpStep = document.querySelector('[data-auth-step="otp"]');
    const emailForm = document.querySelector("[data-email-form]");
    const otpForm = document.querySelector("[data-otp-form]");
    if (!emailStep || !otpStep || !emailForm || !otpForm) return;

    const emailInput = emailForm.querySelector('input[type="email"]');
    const emailWarning = emailStep.querySelector("[data-email-warning]");
    const otpWarning = otpStep.querySelector("[data-otp-warning]");
    const otpEmailDisplay = otpStep.querySelector("[data-otp-email]");
    const otpEmailHidden = otpForm.querySelector("[data-otp-email-input]");
    const otpValueHidden = otpForm.querySelector("[data-otp-value]");
    const otpInputs = Array.from(otpForm.querySelectorAll(".auth-otp-input"));

    function isPupEmail(email) {
        const normalized = email.trim().toLowerCase();
        return normalized.endsWith("@iskolarngbayan.pup.edu.ph") || normalized.endsWith(".iskolarngbayan.pup.edu.ph");
    }

    if (emailInput && emailWarning) {
        emailInput.addEventListener("input", () => {
            emailWarning.hidden = true;
            emailWarning.textContent = "";
        });
    }

    async function postForm(form, action = form.action) {
        const response = await fetch(action, {
            method: "POST",
            body: new FormData(form),
            headers: { Accept: "application/json" }
        });
        const result = await response.json();
        return { response, result };
    }

    function showMessage(element, message) {
        if (!element) return;
        element.textContent = message || "";
        element.hidden = !message;
    }

    emailForm.addEventListener("submit", async (event) => {
        if (!emailForm.checkValidity()) return;
        event.preventDefault();

        const email = emailInput ? emailInput.value.trim() : "";
        if (!isPupEmail(email)) {
            showMessage(emailWarning, "Please use your PUP school email (.iskolarngbayan.pup.edu.ph) to continue.");
            if (emailInput) emailInput.focus();
            return;
        }

        showMessage(emailWarning, "");
        const submitButton = emailForm.querySelector("button[type=submit]");
        if (submitButton) submitButton.disabled = true;
        try {
            const { response, result } = await postForm(emailForm);
            if (!response.ok) {
                showMessage(emailWarning, result.message || "Could not send your verification code.");
                return;
            }

            if (otpEmailDisplay) otpEmailDisplay.textContent = email;
            if (otpEmailHidden) otpEmailHidden.value = email;
            if (otpWarning) showMessage(otpWarning, "");
            otpInputs.forEach((input) => { input.value = ""; });
            emailStep.hidden = true;
            otpStep.hidden = false;
            const resendBtn = otpForm.querySelector("[data-otp-resend]");
            if (resendBtn) {
                resendBtn.disabled = true;
                setTimeout(() => { resendBtn.disabled = false; }, 60000);
            }
            if (otpInputs[0]) otpInputs[0].focus();
        } catch (error) {
            console.error("Could not request an OTP.", error);
            showMessage(emailWarning, "Could not contact the server. Please try again.");
        } finally {
            if (submitButton) submitButton.disabled = false;
        }
    });

    otpInputs.forEach((input, index) => {
        input.addEventListener("input", () => {
            const digit = input.value.replace(/\D/g, "").slice(-1);
            input.value = digit;
            if (digit && index < otpInputs.length - 1) {
                otpInputs[index + 1].focus();
            }
        });

        input.addEventListener("keydown", (event) => {
            if (event.key === "Backspace" && !input.value && index > 0) {
                otpInputs[index - 1].focus();
            }
        });

        input.addEventListener("paste", (event) => {
            const pasted = (event.clipboardData?.getData("text") || "").replace(/\D/g, "");
            if (!pasted) return;
            event.preventDefault();
            otpInputs.forEach((box, idx) => {
                box.value = pasted[idx] || "";
            });
            const nextEmpty = otpInputs.find((box) => !box.value) || otpInputs[otpInputs.length - 1];
            nextEmpty.focus();
        });
    });

    otpForm.addEventListener("submit", async (event) => {
        event.preventDefault();
        const code = otpInputs.map((box) => box.value).join("");
        if (!/^\d{4}$/.test(code)) {
            showMessage(otpWarning, "Enter the 4-digit code sent to your email.");
            return;
        }

        if (otpValueHidden) otpValueHidden.value = code;
        showMessage(otpWarning, "");
        const submitButton = otpForm.querySelector('button[type="submit"]');
        if (submitButton) submitButton.disabled = true;
        try {
            const { response, result } = await postForm(otpForm);
            if (!response.ok) {
                showMessage(otpWarning, result.message || "That code could not be verified.");
                return;
            }

            window.location.assign(result.redirectUrl || "/");
        } catch (error) {
            console.error("Could not verify the OTP.", error);
            showMessage(otpWarning, "Could not contact the server. Please try again.");
        } finally {
            if (submitButton) submitButton.disabled = false;
        }
    });

    const resendBtn = otpForm.querySelector("[data-otp-resend]");
    if (resendBtn) {
        resendBtn.addEventListener("click", async () => {
            if (resendBtn.disabled) return;
            resendBtn.disabled = true;
            showMessage(otpWarning, "");
            try {
                const { response, result } = await postForm(otpForm, emailForm.action);
                if (!response.ok) {
                    showMessage(otpWarning, result.message || "Could not resend your code.");
                    const waitSeconds = Math.max(1, Number(result.retryAfterSeconds) || 5);
                    setTimeout(() => { resendBtn.disabled = false; }, waitSeconds * 1000);
                    return;
                }

                otpInputs.forEach((box) => { box.value = ""; });
                if (otpValueHidden) otpValueHidden.value = "";
                showMessage(otpWarning, "A new code was sent to your email.");
                if (otpInputs[0]) otpInputs[0].focus();
                setTimeout(() => { resendBtn.disabled = false; }, 60000);
            } catch (error) {
                console.error("Could not resend the OTP.", error);
                showMessage(otpWarning, "Could not contact the server. Please try again.");
                resendBtn.disabled = false;
            }
        });
    }
})();
