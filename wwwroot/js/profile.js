(() => {
    const STORAGE_KEY = "klassroom_profile";
    const avatarEl = document.querySelector("[data-profile-avatar]");
    const nameEl = document.querySelector("[data-profile-name]");
    const subtitleEl = document.querySelector("[data-profile-subtitle]");
    const formEl = document.querySelector("[data-profile-form]");
    const errorEl = document.querySelector("[data-profile-error]");
    const signOutForm = document.querySelector("[data-signout-form]");

    if (!avatarEl || !nameEl || !subtitleEl || !formEl) return;

    function formatProgramSection(program, section) {
        const cleanProgram = (program ?? "").trim();
        const cleanSection = (section ?? "").trim();
        if (!cleanProgram) return cleanSection;
        if (!cleanSection) return cleanProgram;
        if (cleanSection.toUpperCase().startsWith(cleanProgram.toUpperCase())) {
            return cleanSection;
        }
        return `${cleanProgram} ${cleanSection}`;
    }

    function applyProfile(profile) {
        const cleanName = (profile.name ?? "").trim();
        const initial = cleanName ? cleanName.charAt(0).toUpperCase() : "P";
        const programSection = formatProgramSection(profile.program, profile.section);

        avatarEl.textContent = initial;
        nameEl.textContent = cleanName || "PUP Student";
        subtitleEl.textContent = programSection || "—";
        subtitleEl.classList.add("is-filled");
        formEl.hidden = true;
    }

    function showError(message) {
        if (!errorEl) return;
        errorEl.textContent = message;
        errorEl.hidden = !message;
    }

    try {
        const saved = localStorage.getItem(STORAGE_KEY);
        if (saved) {
            const parsed = JSON.parse(saved);
            if (parsed && parsed.name) {
                applyProfile(parsed);
            }
        }
    } catch {
        // Ignore invalid storage entries
    }

    formEl.addEventListener("submit", (event) => {
        event.preventDefault();
        const formData = new FormData(formEl);
        const name = String(formData.get("name") ?? "").trim();
        const program = String(formData.get("program") ?? "").trim();
        const section = String(formData.get("section") ?? "").trim();

        if (!name || !program || !section) {
            showError("Please fill in your Name, Program, and Section.");
            return;
        }

        const profile = { name, program, section };
        try {
            localStorage.setItem(STORAGE_KEY, JSON.stringify(profile));
        } catch {
            // Continue in-memory if storage is blocked
        }

        showError("");
        applyProfile(profile);
    });

    if (signOutForm) {
        signOutForm.addEventListener("submit", () => {
            try {
                localStorage.removeItem(STORAGE_KEY);
            } catch {
                // Ignore storage errors
            }
        });
    }
})();
