(() => {
    const rooms = Array.from(document.querySelectorAll("[data-room-id]"));
    const sheet = document.querySelector("[data-room-sheet]");
    if (!rooms.length || !sheet) return;

    const titleEl = sheet.querySelector("[data-sheet-title]");
    const badgeEl = sheet.querySelector("[data-sheet-badge]");
    const actionBtn = sheet.querySelector("[data-sheet-action]");
    const closeBtns = Array.from(sheet.querySelectorAll("[data-sheet-close]"));
    const selectedRoomEl = document.querySelector("[data-selected-room]");

    let activeRoomBtn = null;

    function formatStatus(status) {
        if (status === "reserved") return "Reserved";
        if (status === "occupied") return "Occupied";
        return "Vacant";
    }

    function openSheet(roomBtn) {
        activeRoomBtn = roomBtn;
        const roomId = roomBtn.getAttribute("data-room-id") ?? "";
        const status = roomBtn.getAttribute("data-status") ?? "vacant";

        if (titleEl) titleEl.textContent = `Room ${roomId}`;
        if (badgeEl) {
            badgeEl.textContent = formatStatus(status);
            badgeEl.setAttribute("data-status", status);
        }
        if (actionBtn) {
            if (status === "vacant") {
                actionBtn.textContent = `Reserve ${roomId}`;
                actionBtn.hidden = false;
            } else if (status === "reserved") {
                actionBtn.textContent = `Cancel reservation`;
                actionBtn.hidden = false;
            } else {
                actionBtn.hidden = true;
            }
        }

        sheet.hidden = false;
        document.body.style.overflow = "hidden";
    }

    function closeSheet() {
        sheet.hidden = true;
        document.body.style.overflow = "";
        activeRoomBtn = null;
    }

    rooms.forEach((btn) => {
        btn.addEventListener("click", () => openSheet(btn));
    });

    function syncSelectedRooms() {
        if (!selectedRoomEl) return;
        const reservedIds = rooms
            .filter((btn) => btn.getAttribute("data-status") === "reserved")
            .map((btn) => btn.getAttribute("data-room-id"))
            .filter(Boolean);

        selectedRoomEl.textContent = reservedIds.length ? reservedIds.join(", ") : "—";
    }

    if (actionBtn) {
        actionBtn.addEventListener("click", () => {
            if (!activeRoomBtn) return;
            const roomId = activeRoomBtn.getAttribute("data-room-id") ?? "";
            const current = activeRoomBtn.getAttribute("data-status") ?? "vacant";
            const next = current === "vacant" ? "reserved" : "vacant";

            activeRoomBtn.setAttribute("data-status", next);
            activeRoomBtn.setAttribute("aria-label", `Room ${roomId}, ${formatStatus(next)}`);
            syncSelectedRooms();

            closeSheet();
        });
    }

    closeBtns.forEach((btn) => btn.addEventListener("click", closeSheet));

    sheet.addEventListener("click", (event) => {
        if (event.target === sheet) closeSheet();
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && !sheet.hidden) {
            closeSheet();
        }
    });
})();
