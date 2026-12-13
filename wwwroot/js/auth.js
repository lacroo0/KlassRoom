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
