(() => {
    const rooms = Array.from(document.querySelectorAll("[data-room-id]"));
    const modal = document.querySelector("[data-room-sheet]");
    if (!rooms.length || !modal) return;

    const headerTitleEl = modal.querySelector("[data-modal-header-title]");
    const closeBtns = Array.from(modal.querySelectorAll("[data-sheet-close]"));

    const reserveForm = modal.querySelector("[data-reserve-form]");
    const reserveRoomNameEl = modal.querySelector("[data-reserve-room-name]");
    const reserveErrorEl = modal.querySelector("[data-reserve-error]");
    const reservationDateInput = reserveForm?.querySelector('[name="reservationDate"]');

    const detailsView = modal.querySelector("[data-details-view]");
    const detailsRoomNameEl = modal.querySelector("[data-details-room-name]");
    const detailsBadgeEl = modal.querySelector("[data-details-badge]");
    const detailSectionEl = modal.querySelector("[data-detail-section]");
    const detailSubjectEl = modal.querySelector("[data-detail-subject]");
    const detailProfessorEl = modal.querySelector("[data-detail-professor]");
    const detailTimeEl = modal.querySelector("[data-detail-time]");
    const detailsNoticeEl = modal.querySelector("[data-details-notice]");
    const cancelErrorEl = modal.querySelector("[data-cancel-error]");
    const cancelBtn = modal.querySelector("[data-cancel-reservation]");

    const summarySectionEl = document.querySelector("[data-summary-section]");
    const summaryTimeEl = document.querySelector("[data-summary-time]");
    const selectedRoomEl = document.querySelector("[data-selected-room]");
    const logsListEl = document.querySelector("[data-reservation-logs]");
    const profileAlertEl = document.querySelector("[data-profile-alert]");
    const loadErrorEl = document.querySelector("[data-reservation-load-error]");
    const lastUpdatedEl = document.querySelector("[data-last-updated]");

    const reservations = new Map();
    let activeRoomBtn = null;
    let reservationsLoaded = false;
    let refreshInProgress = false;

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

    function toTimeInputValue(value) {
        return String(value ?? "").slice(0, 5);
    }

    function getReservationStatus(reservation) {
        const reservationDate = reservation.reservationDate;
        const startsAt = new Date(
            `${reservationDate}T${toTimeInputValue(reservation.startTime)}:00`);
        const endsAt = new Date(
            `${reservationDate}T${toTimeInputValue(reservation.endTime)}:00`);
        const now = new Date();

        if (endsAt <= now) return "vacant";
        return startsAt <= now ? "occupied" : "reserved";
    }

    function renderRoomLabel(button, roomId, reservation, status) {
        button.replaceChildren();

        const roomLabel = document.createElement("span");
        roomLabel.textContent = roomId;
        button.append(roomLabel);

        if (status === "occupied" && reservation) {
            const timeLabel = document.createElement("span");
            timeLabel.className = "floor-room__time";
            timeLabel.textContent =
                `(${formatTime(toTimeInputValue(reservation.startTime))} - ${formatTime(toTimeInputValue(reservation.endTime))})`;
            button.append(timeLabel);
        }
    }

    function formatDate(dateString) {
        if (!dateString) return "";
        const date = new Date(`${dateString}T00:00:00`);
        return Number.isNaN(date.getTime())
            ? dateString
            : date.toLocaleDateString(undefined, { month: "short", day: "numeric", year: "numeric" });
    }

    function dateInputValue(date) {
        const year = date.getFullYear();
        const month = String(date.getMonth() + 1).padStart(2, "0");
        const day = String(date.getDate()).padStart(2, "0");
        return `${year}-${month}-${day}`;
    }

    function configureDateInput() {
        if (!reservationDateInput) return;
        const today = new Date();
        const tomorrow = new Date(today);
        tomorrow.setDate(tomorrow.getDate() + 1);
        reservationDateInput.min = dateInputValue(today);
        reservationDateInput.max = dateInputValue(tomorrow);
        if (!reservationDateInput.value
            || reservationDateInput.value < reservationDateInput.min
            || reservationDateInput.value > reservationDateInput.max) {
            reservationDateInput.value = reservationDateInput.min;
        }
    }

    function showReserveError(message) {
        if (!reserveErrorEl) return;
        reserveErrorEl.textContent = message;
        reserveErrorEl.hidden = !message;
    }

    function showLoadError(message) {
        if (!loadErrorEl) return;
        loadErrorEl.textContent = message;
        loadErrorEl.hidden = !message;
    }

    function showCancelError(message) {
        if (!cancelErrorEl) return;
        cancelErrorEl.textContent = message;
        cancelErrorEl.hidden = !message;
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
        const resSection = normalizeSection(reservation.programAndSection);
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
            configureDateInput();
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
        showCancelError("");
        if (headerTitleEl) headerTitleEl.textContent = "Room Details";
        if (detailsRoomNameEl) detailsRoomNameEl.textContent = `Room ${roomId}`;
        if (detailsBadgeEl) {
            detailsBadgeEl.textContent = formatStatus(status);
            detailsBadgeEl.setAttribute("data-status", status);
        }
        if (detailSectionEl) detailSectionEl.textContent = info?.programAndSection ?? "—";
        if (detailSubjectEl) detailSubjectEl.textContent = info?.subject ?? "—";
        if (detailProfessorEl) detailProfessorEl.textContent = info?.professor ?? "—";
        if (detailTimeEl) {
            detailTimeEl.textContent = info
                ? `${formatDate(info.reservationDate)} · ${formatTime(toTimeInputValue(info.startTime))} - ${formatTime(toTimeInputValue(info.endTime))}`
                : "—";
        }
        if (detailsNoticeEl) {
            detailsNoticeEl.textContent =
                status === "occupied"
                    ? "This room is currently occupied."
                    : "This room is currently reserved.";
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

        matchingReservations.sort((left, right) => {
            const leftTime = new Date(`${left.info.reservationDate}T${toTimeInputValue(left.info.startTime)}:00`);
            const rightTime = new Date(`${right.info.reservationDate}T${toTimeInputValue(right.info.startTime)}:00`);
            return leftTime - rightTime;
        });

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
    }

    async function readResponse(response) {
        const content = await response.json().catch(() => null);
        if (!response.ok) {
            throw new Error(content?.message ?? content?.title ?? `Request failed (${response.status}).`);
        }
        return content;
    }

    function applyReservations(items) {
        reservations.clear();
        items.forEach((reservation) => {
            reservations.set(reservation.roomCode, reservation);
        });

        rooms.forEach((btn) => {
            const roomId = btn.getAttribute("data-room-id") ?? "";
            const reservation = reservations.get(roomId);
            const status = reservation ? getReservationStatus(reservation) : "vacant";
            btn.setAttribute("data-status", status);
            btn.setAttribute("aria-label", `Room ${roomId}, ${formatStatus(status)}`);
            renderRoomLabel(btn, roomId, reservation, status);
            btn.disabled = false;
        });

        if (logsListEl) {
            logsListEl.replaceChildren();
            [...reservations.values()]
                .sort((left, right) => new Date(left.createdAt) - new Date(right.createdAt))
                .forEach((reservation) => {
                    appendReservationLog(
                        reservation.programAndSection,
                        reservation.roomCode,
                        toTimeInputValue(reservation.startTime),
                        toTimeInputValue(reservation.endTime),
                        reservation.createdAt);
                });
        }

        syncSummary();
        if (lastUpdatedEl) {
            const formatted = new Date().toLocaleTimeString(
                [],
                { hour: "numeric", minute: "2-digit" });
            lastUpdatedEl.textContent = `Last updated: ${formatted}`;
        }

        if (activeRoomBtn && !modal.hidden) {
            const roomId = activeRoomBtn.getAttribute("data-room-id") ?? "";
            const reservation = reservations.get(roomId);
            const detailsAreOpen = detailsView && !detailsView.hidden;

            if (reservation) {
                openDetailsView(roomId, reservation.status);
            } else if (detailsAreOpen) {
                closeModal();
            }
        }
    }

    async function refreshReservations() {
        if (refreshInProgress) return;
        refreshInProgress = true;
        try {
            const response = await fetch("/api/reservations", { cache: "no-store" });
            const reservationsFromServer = await readResponse(response);
            if (!Array.isArray(reservationsFromServer)) {
                throw new Error("The server returned an invalid reservations response.");
            }
            applyReservations(reservationsFromServer);
            reservationsLoaded = true;
            showLoadError("");
        } catch (error) {
            showLoadError(`Could not load reservations from the database. ${error.message}`);
            if (!reservationsLoaded) {
                rooms.forEach((btn) => { btn.disabled = true; });
            }
        } finally {
            refreshInProgress = false;
        }
    }

    rooms.forEach((btn) => {
        btn.disabled = true;
        btn.addEventListener("click", () => openModal(btn));
    });

    if (reserveForm) {
        reserveForm.addEventListener("submit", async (event) => {
            event.preventDefault();
            if (!activeRoomBtn) return;

            const formData = new FormData(reserveForm);
            const section = String(formData.get("section") ?? "").trim();
            const professor = String(formData.get("professor") ?? "").trim();
            const subject = String(formData.get("subject") ?? "").trim();
            const reservationDate = String(formData.get("reservationDate") ?? "").trim();
            const startTime = String(formData.get("startTime") ?? "").trim();
            const endTime = String(formData.get("endTime") ?? "").trim();

            if (!section || !professor || !subject || !reservationDate || !startTime || !endTime) {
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

            const startsAt = new Date(`${reservationDate}T${startTime}:00`);
            const now = new Date();
            if (startsAt <= now) {
                showReserveError("Choose a start time in the future.");
                return;
            }
            if (startsAt.getTime() > now.getTime() + 24 * 60 * 60 * 1000) {
                showReserveError("Reservations can only be made up to 24 hours in advance.");
                return;
            }

            const roomCode = activeRoomBtn.getAttribute("data-room-id") ?? "";
            const submitButton = reserveForm.querySelector('[type="submit"]');
            if (submitButton) submitButton.disabled = true;
            showReserveError("");

            try {
                const response = await fetch("/api/reservations", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify({
                        roomCode,
                        reservationDate,
                        programAndSection: section,
                        professor,
                        subject,
                        startTime,
                        endTime
                    })
                });
                const createdReservation = await readResponse(response);
                reservations.set(roomCode, createdReservation);
                applyReservations([...reservations.values()]);
                reserveForm.reset();
                closeModal();
            } catch (error) {
                showReserveError(error.message);
            } finally {
                if (submitButton) submitButton.disabled = false;
            }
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

    function appendReservationLog(section, roomId, startTime, endTime, createdAt = null) {
        if (!logsListEl) return;

        const now = createdAt ? new Date(createdAt) : new Date();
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
        cancelBtn.addEventListener("click", async () => {
            if (!activeRoomBtn) return;
            const roomId = activeRoomBtn.getAttribute("data-room-id") ?? "";
            const reservation = reservations.get(roomId);
            if (!reservation) return;

            cancelBtn.disabled = true;
            try {
                const response = await fetch(`/api/reservations/${reservation.id}`, { method: "DELETE" });
                if (!response.ok) await readResponse(response);
                reservations.delete(roomId);
                applyReservations([...reservations.values()]);
                closeModal();
            } catch (error) {
                showCancelError(error.message);
            } finally {
                cancelBtn.disabled = false;
            }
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

    rooms.forEach((btn) => { btn.disabled = true; });
    void refreshReservations();
    window.setInterval(() => { void refreshReservations(); }, 10000);
})();
