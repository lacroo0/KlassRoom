(() => {
    const rooms = Array.from(document.querySelectorAll("[data-room-id]"));
    const modal = document.querySelector("[data-room-sheet]");
    if (!rooms.length || !modal) return;

    const headerTitleEl = modal.querySelector("[data-modal-header-title]");
    const closeBtns = Array.from(modal.querySelectorAll("[data-sheet-close]"));

    const reserveForm = modal.querySelector("[data-reserve-form]");
    const reserveRoomNameEl = modal.querySelector("[data-reserve-room-name]");
    const reserveErrorEl = modal.querySelector("[data-reserve-error]");

    const detailsView = modal.querySelector("[data-details-view]");
    const detailsRoomNameEl = modal.querySelector("[data-details-room-name]");
    const detailsBadgeEl = modal.querySelector("[data-details-badge]");
    const detailSectionEl = modal.querySelector("[data-detail-section]");
    const detailSubjectEl = modal.querySelector("[data-detail-subject]");
    const detailProfessorEl = modal.querySelector("[data-detail-professor]");
    const detailTimeEl = modal.querySelector("[data-detail-time]");
    const detailsNoticeEl = modal.querySelector("[data-details-notice]");
    const cancelBtn = modal.querySelector("[data-cancel-reservation]");

    const summarySectionEl = document.querySelector("[data-summary-section]");
    const summaryTimeEl = document.querySelector("[data-summary-time]");
    const selectedRoomEl = document.querySelector("[data-selected-room]");
    const lastUpdatedEl = document.querySelector("[data-last-updated]");

    function updateLastUpdated() {
        if (!lastUpdatedEl) return;
        const now = new Date();
        const formatted = now.toLocaleTimeString([], { hour: "numeric", minute: "2-digit" });
        lastUpdatedEl.textContent = `Last updated: ${formatted}`;
    }
    const logsListEl = document.querySelector("[data-reservation-logs]");
    const profileAlertEl = document.querySelector("[data-profile-alert]");

    const reservations = new Map();
    let activeRoomBtn = null;

    function formatStatus(status) {
        if (status === "reserved") return "Reserved";
        if (status === "occupied") return "Occupied";
        return "Vacant";
    }

    function formatTime(hhmm) {
        if (!hhmm || !hhmm.includes(":")) return hhmm || "—";
        const [hourStr, minuteStr] = hhmm.split(":");
        const hour24 = Number(hourStr);
        if (Number.isNaN(hour24)) return hhmm;
        const period = hour24 >= 12 ? "PM" : "AM";
        const hour12 = hour24 % 12 || 12;
        return `${hour12}:${minuteStr} ${period}`;
    }

    function getCurrentHHMM() {
        const now = new Date();
        const hh = String(now.getHours()).padStart(2, "0");
        const mm = String(now.getMinutes()).padStart(2, "0");
        return `${hh}:${mm}`;
    }

    function getMinutesLeft(endTime) {
        if (!endTime || !endTime.includes(":")) return null;
        const [endH, endM] = endTime.split(":").map(Number);
        if (Number.isNaN(endH) || Number.isNaN(endM)) return null;
        const now = new Date();
        const nowMinutes = now.getHours() * 60 + now.getMinutes();
        const endMinutes = endH * 60 + endM;
        const diff = endMinutes - nowMinutes;
        return diff > 0 ? diff : 0;
    }

    function renderRoomLabel(btn, roomId, info, status) {
        if (status === "occupied" && info) {
            const timeText = `(${formatTime(info.startTime)} - ${formatTime(info.endTime)})`;
            const minsLeft = getMinutesLeft(info.endTime);
            const remainingHtml = minsLeft !== null
                ? `<span class="floor-room__remaining">${minsLeft} min left</span>`
                : "";
            btn.innerHTML = `<span>${roomId}</span><span class="floor-room__time">${timeText}</span>${remainingHtml}`;
            return;
        }
        btn.innerHTML = `<span>${roomId}</span>`;
    }

    function syncRoomStatuses() {
        const currentHHMM = getCurrentHHMM();
        rooms.forEach((btn) => {
            const roomId = btn.getAttribute("data-room-id") ?? "";
            const info = reservations.get(roomId);
            if (!info) {
                btn.setAttribute("data-status", "vacant");
                btn.setAttribute("aria-label", `Room ${roomId}, Vacant`);
                renderRoomLabel(btn, roomId, null, "vacant");
                return;
            }

            let status = "reserved";
            if (currentHHMM >= info.endTime) {
                reservations.delete(roomId);
                status = "vacant";
            } else if (currentHHMM >= info.startTime) {
                status = "occupied";
            }

            btn.setAttribute("data-status", status);
            btn.setAttribute("aria-label", `Room ${roomId}, ${formatStatus(status)}`);
            renderRoomLabel(btn, roomId, info, status);
        });
    }

    function showReserveError(message) {
        if (!reserveErrorEl) return;
        reserveErrorEl.textContent = message;
        reserveErrorEl.hidden = !message;
    }

    function normalizeSection(value) {
        return String(value ?? "").trim().replace(/\s+/g, " ").toUpperCase();
    }

    function getProfile() {
        try {
            const raw = localStorage.getItem("klassroom_profile");
            if (!raw) return null;
            const parsed = JSON.parse(raw);
            const program = (parsed?.program ?? "").trim();
            const section = (parsed?.section ?? "").trim();
            const programSection = !program
                ? section
                : !section
                    ? program
                    : section.toUpperCase().startsWith(program.toUpperCase())
                        ? section
                        : `${program} ${section}`;

            if (!programSection) return null;
            return { program, section, programSection };
        } catch {
            return null;
        }
    }

    function getProfileProgramSection() {
        return getProfile()?.programSection ?? "";
    }

    function isReservationForUserSection(reservation, profile) {
        if (!reservation || !profile) return false;
        const resSection = normalizeSection(reservation.section);
        const targetFull = normalizeSection(profile.programSection);
        const targetSection = normalizeSection(profile.section);
        if (!resSection || !targetFull) return false;
        return resSection === targetFull || (Boolean(targetSection) && resSection === targetSection);
    }

    function openReserveView(roomId) {
        if (headerTitleEl) headerTitleEl.textContent = "Reserve a Room";
        if (reserveRoomNameEl) reserveRoomNameEl.textContent = `Room ${roomId}`;
        if (reserveForm) {
            reserveForm.hidden = false;
            const sectionInput = reserveForm.querySelector('[name="section"]');
            const profileSection = getProfileProgramSection();
            if (sectionInput && !sectionInput.value.trim() && profileSection) {
                sectionInput.value = profileSection;
            }
        }
        if (detailsView) detailsView.hidden = true;
        showReserveError("");
    }

    function openDetailsView(roomId, status) {
        const info = reservations.get(roomId);
        if (headerTitleEl) headerTitleEl.textContent = "Room Details";
        if (detailsRoomNameEl) detailsRoomNameEl.textContent = `Room ${roomId}`;
        if (detailsBadgeEl) {
            detailsBadgeEl.textContent = formatStatus(status);
            detailsBadgeEl.setAttribute("data-status", status);
        }
        if (detailSectionEl) detailSectionEl.textContent = info?.section ?? "—";
        if (detailSubjectEl) detailSubjectEl.textContent = info?.subject ?? "—";
        if (detailProfessorEl) detailProfessorEl.textContent = info?.professor ?? "—";
        if (detailTimeEl) {
            detailTimeEl.textContent = info
                ? `${formatTime(info.startTime)} - ${formatTime(info.endTime)}`
                : "—";
        }
        if (detailsNoticeEl) {
            if (status === "occupied") {
                const minsLeft = info ? getMinutesLeft(info.endTime) : null;
                detailsNoticeEl.textContent = minsLeft !== null
                    ? `This room is currently occupied (${minsLeft} min left).`
                    : "This room is currently occupied.";
            } else {
                detailsNoticeEl.textContent = "This room is currently reserved.";
            }
        }
        if (cancelBtn) cancelBtn.hidden = status !== "reserved";
        if (reserveForm) reserveForm.hidden = true;
        if (detailsView) detailsView.hidden = false;
    }

    function openModal(roomBtn) {
        activeRoomBtn = roomBtn;
        const roomId = roomBtn.getAttribute("data-room-id") ?? "";
        const status = roomBtn.getAttribute("data-status") ?? "vacant";

        if (status === "vacant") {
            openReserveView(roomId);
        } else {
            openDetailsView(roomId, status);
        }

        modal.hidden = false;
        document.body.style.overflow = "hidden";
    }

    function closeModal() {
        modal.hidden = true;
        document.body.style.overflow = "";
        activeRoomBtn = null;
        showReserveError("");
    }

    function syncSummary() {
        const profile = getProfile();
        if (profileAlertEl) {
            profileAlertEl.hidden = Boolean(profile);
        }
        const matchingReservations = rooms
            .filter((btn) => btn.getAttribute("data-status") === "reserved")
            .map((btn) => {
                const roomId = btn.getAttribute("data-room-id");
                return roomId ? { roomId, info: reservations.get(roomId) } : null;
            })
            .filter((item) => item && isReservationForUserSection(item.info, profile));

        if (selectedRoomEl) {
            selectedRoomEl.textContent = matchingReservations.map((item) => item.roomId).join(", ");
        }

        const latestInfo = matchingReservations.length
            ? matchingReservations[matchingReservations.length - 1].info
            : null;

        if (summarySectionEl) {
            summarySectionEl.textContent = profile ? profile.programSection : "";
        }
        if (summaryTimeEl) {
            summaryTimeEl.textContent = latestInfo
                ? `${formatTime(latestInfo.startTime)} - ${formatTime(latestInfo.endTime)}`
                : "";
        }
        updateLastUpdated();
    }

    rooms.forEach((btn) => {
        btn.addEventListener("click", () => openModal(btn));
    });

    if (reserveForm) {
        reserveForm.addEventListener("submit", (event) => {
            event.preventDefault();
            if (!activeRoomBtn) return;

            const formData = new FormData(reserveForm);
            const section = String(formData.get("section") ?? "").trim();
            const professor = String(formData.get("professor") ?? "").trim();
            const subject = String(formData.get("subject") ?? "").trim();
            const startTime = String(formData.get("startTime") ?? "").trim();
            const endTime = String(formData.get("endTime") ?? "").trim();

            if (!section || !professor || !subject || !startTime || !endTime) {
                showReserveError("Please complete all reservation details.");
                return;
            }

            if (startTime < "05:00" || endTime > "21:00") {
                showReserveError("Reservations are only allowed between 5:00 AM and 9:00 PM.");
                return;
            }

            if (endTime <= startTime) {
                showReserveError("End Time must be later than Start Time.");
                return;
            }

            const roomId = activeRoomBtn.getAttribute("data-room-id") ?? "";
            reservations.set(roomId, { section, professor, subject, startTime, endTime });

            syncRoomStatuses();
            syncSummary();
            appendReservationLog(section, roomId, startTime, endTime);
            reserveForm.reset();
            closeModal();
        });
    }

    function formatTime12h(time24) {
        const [hStr, mStr] = time24.split(":");
        const h = Number(hStr);
        if (Number.isNaN(h)) return time24;
        const suffix = h >= 12 ? "pm" : "am";
        const hour12 = h % 12 || 12;
        return `${hour12}:${mStr} ${suffix}`;
    }

    function appendReservationLog(section, roomId, startTime, endTime) {
        if (!logsListEl) return;

        const now = new Date();
        const nowHours = now.getHours();
        const nowMinutes = String(now.getMinutes()).padStart(2, "0");
        const nowSuffix = nowHours >= 12 ? "pm" : "am";
        const nowTime = `${nowHours % 12 || 12}:${nowMinutes} ${nowSuffix}`;

        const li = document.createElement("li");
        li.className = "dash-logs__item";

        const makeSpan = (cls, text) => {
            const span = document.createElement("span");
            span.className = cls;
            span.textContent = text;
            return span;
        };

        li.append(
            makeSpan("log-time", nowTime),
            " ",
            makeSpan("log-section", section),
            " ",
            makeSpan("log-desc", "reserved a room at"),
            " ",
            makeSpan("log-room", `room ${roomId}`),
            " ",
            makeSpan("log-desc", "from"),
            " ",
            makeSpan("log-window", `${formatTime12h(startTime)} to ${formatTime12h(endTime)}`)
        );

        logsListEl.append(li);
        if (logsListEl.parentElement) {
            logsListEl.parentElement.scrollTop = logsListEl.parentElement.scrollHeight;
        }
    }

    if (cancelBtn) {
        cancelBtn.addEventListener("click", () => {
            if (!activeRoomBtn) return;
            const roomId = activeRoomBtn.getAttribute("data-room-id") ?? "";
            reservations.delete(roomId);

            activeRoomBtn.setAttribute("data-status", "vacant");
            activeRoomBtn.setAttribute("aria-label", `Room ${roomId}, Vacant`);
            syncSummary();
            closeModal();
        });
    }

    closeBtns.forEach((btn) => btn.addEventListener("click", closeModal));

    modal.addEventListener("click", (event) => {
        if (event.target === modal) closeModal();
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && !modal.hidden) {
            closeModal();
        }
    });

    syncRoomStatuses();
    syncSummary();
    setInterval(() => {
        syncRoomStatuses();
        syncSummary();
    }, 30000);
})();
