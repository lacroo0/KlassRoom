(() => {
    const rooms = Array.from(document.querySelectorAll("[data-room-id]"));
    const modal = document.querySelector("[data-room-sheet]");
    if (!rooms.length || !modal) return;

    const headerTitleEl = modal.querySelector("[data-modal-header-title]");
    const closeBtns = Array.from(modal.querySelectorAll("[data-sheet-close]"));

    const reserveForm = modal.querySelector("[data-reserve-form]");
    const reserveRoomNameEl = modal.querySelector("[data-reserve-room-name]");
    const reserveErrorEl = modal.querySelector("[data-reserve-error]");
    const hoursClosedEl = modal.querySelector("[data-hours-closed]");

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
    const liveStatusEl = document.querySelector("[data-live-status]");

    let liveUpdateStatus = "Connecting to live updates...";

    function updateLastUpdated() {
        if (!lastUpdatedEl) return;
        const now = getServerNow();
        const formatted = now.toLocaleTimeString([], { hour: "numeric", minute: "2-digit" });
        lastUpdatedEl.textContent = `Last updated: ${formatted}`;
    }

    function setLiveUpdateStatus(status, state = "connecting") {
        liveUpdateStatus = status;
        if (liveStatusEl) {
            liveStatusEl.textContent = status;
            liveStatusEl.dataset.state = state;
        } else {
            updateLastUpdated();
        }
    }

    const logsListEl = document.querySelector("[data-reservation-logs]");
    const profileAlertEl = document.querySelector("[data-profile-alert]");

    const reservations = new Map();
    let activeRoomBtn = null;
    let liveConnection = null;
    let serverClockOffsetMs = 0;
    let serverClockSynced = false;
    let refreshTimeoutId = null;
    let dailyResetWarningResetAt = null;
    const refreshIntervalMs = 60000;
    let nextRefreshAt = (Math.floor(Date.now() / refreshIntervalMs) + 1) * refreshIntervalMs;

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

    function getServerNow() {
        return new Date(Date.now() + serverClockOffsetMs);
    }

    function getCurrentHHMM() {
        const now = getServerNow();
        const hh = String(now.getHours()).padStart(2, "0");
        const mm = String(now.getMinutes()).padStart(2, "0");
        return `${hh}:${mm}`;
    }

    function getMinutesLeft(endTime) {
        if (!endTime || !endTime.includes(":")) return null;
        const [endH, endM] = endTime.split(":").map(Number);
        if (Number.isNaN(endH) || Number.isNaN(endM)) return null;
        const now = getServerNow();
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

    function applyReservations(snapshot, appendNewLogs = false) {
        const nextReservations = snapshot && typeof snapshot === "object" ? snapshot : {};
        Object.entries(nextReservations).forEach(([roomId, info]) => {
            const previousReservation = reservations.get(roomId);
            if (appendNewLogs && previousReservation?.reservedAt !== info.reservedAt) {
                appendReservationLog(info.section, roomId, info.startTime, info.endTime, info.reservedAt);
            }
        });

        reservations.clear();
        Object.entries(nextReservations).forEach(([roomId, info]) => {
            reservations.set(roomId, info);
        });
        syncRoomStatuses();
        syncSummary();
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
        updateReservationAvailability();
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
        reserveForm.addEventListener("submit", async (event) => {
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

            if (startTime < "05:01" || endTime > "21:00") {
                showReserveError("Reservations are only allowed between 5:01 AM and 9:00 PM.");
                return;
            }

            if (!isReservationWindowOpen()) {
                updateReservationAvailability();
                showReserveError("Reservations are unavailable from 9:01 PM until 5:00 AM.");
                return;
            }

            if (endTime <= startTime) {
                showReserveError("End Time must be later than Start Time.");
                return;
            }

            if (endTime <= getCurrentHHMM()) {
                showReserveError("The reservation end time must be later than the current time.");
                return;
            }

            const roomId = activeRoomBtn.getAttribute("data-room-id") ?? "";
            if (!liveConnection || liveConnection.state !== signalR.HubConnectionState.Connected) {
                showReserveError("Live updates are not connected. Please wait and try again.");
                return;
            }

            const reservation = {
                roomId,
                section,
                professor,
                subject,
                startTime,
                endTime,
                reservedAt: getServerNow().toISOString()
            };
            const submitButton = reserveForm.querySelector('[type="submit"]');
            reserveForm.dataset.submitting = "true";
            if (submitButton) submitButton.disabled = true;
            showReserveError("");

            try {
                await liveConnection.invoke("ReserveRoom", reservation);
                reserveForm.reset();
                closeModal();
            } catch (error) {
                console.error("Could not create the reservation.", error);
                showReserveError(error?.message || "Unable to reserve this room.");
            } finally {
                delete reserveForm.dataset.submitting;
                updateReservationAvailability();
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

    function appendReservationLog(section, roomId, startTime, endTime, reservedAt = null) {
        if (!logsListEl) return;

        const now = reservedAt ? new Date(reservedAt) : getServerNow();
        const nowHours = now.getHours();
        const nowMinutes = String(now.getMinutes()).padStart(2, "0");
        const nowSuffix = nowHours >= 12 ? "pm" : "am";
        const timeText = `${nowHours % 12 || 12}:${nowMinutes} ${nowSuffix}`;
        const nowTime = now.toDateString() === getServerNow().toDateString()
            ? timeText
            : `${now.toLocaleDateString([], { month: "short", day: "numeric" })} ${timeText}`;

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

    function renderDailyResetWarning() {
        if (!logsListEl) return;

        logsListEl.querySelector(".dash-logs__item--warning:not(.dash-logs__item--countdown)")?.remove();
        const now = getServerNow();
        if (!dailyResetWarningResetAt
            || dailyResetWarningResetAt - now > 60000
            || now >= dailyResetWarningResetAt)
        {
            return;
        }

        const hours = now.getHours();
        const minutes = String(now.getMinutes()).padStart(2, "0");
        const timeText = `${hours % 12 || 12}:${minutes} ${hours >= 12 ? "pm" : "am"}`;
        const item = document.createElement("li");
        item.className = "dash-logs__item dash-logs__item--warning";

        const time = document.createElement("span");
        time.className = "log-time";
        time.textContent = timeText;

        const message = document.createElement("span");
        message.className = "log-warning";
        message.textContent = " Daily refresh at 9:00 pm. All reservations and room details will be cleared; reservation history will remain.";

        item.append(time, message);
        logsListEl.append(item);
    }

    function renderDailyResetCountdown() {
        if (!logsListEl) return;

        logsListEl.querySelector(".dash-logs__item--countdown")?.remove();
        if (!dailyResetWarningResetAt) return;

        const now = getServerNow();
        const secondsRemaining = Math.ceil((dailyResetWarningResetAt - now) / 1000);
        if (secondsRemaining < 1 || secondsRemaining > 10) return;

        const hours = now.getHours();
        const minutes = String(now.getMinutes()).padStart(2, "0");
        const timeText = `${hours % 12 || 12}:${minutes} ${hours >= 12 ? "pm" : "am"}`;
        const item = document.createElement("li");
        item.className = "dash-logs__item dash-logs__item--warning dash-logs__item--countdown";

        const time = document.createElement("span");
        time.className = "log-time";
        time.textContent = timeText;

        const message = document.createElement("span");
        message.className = "log-warning";
        message.textContent = ` Daily reset in ${secondsRemaining} second${secondsRemaining === 1 ? "" : "s"}.`;

        item.append(time, message);
        logsListEl.append(item);
    }

    async function refreshReservationLogs() {
        const history = await liveConnection.invoke("GetReservationHistory");
        if (!Array.isArray(history)) {
            throw new Error("The server returned an invalid reservation history.");
        }

        if (!logsListEl) return;
        logsListEl.replaceChildren();
        const now = getServerNow();
        if (now.getHours() < 21) {
            history
                .filter((reservation) => {
                    const reservedAt = new Date(Date.parse(reservation.reservedAt) + serverClockOffsetMs);
                    return Number.isFinite(reservedAt.getTime())
                        && reservedAt.toDateString() === now.toDateString();
                })
                .sort((left, right) => Date.parse(left.reservedAt) - Date.parse(right.reservedAt))
                .forEach((reservation) => {
                    appendReservationLog(
                        reservation.section,
                        reservation.roomId,
                        reservation.startTime,
                        reservation.endTime,
                        reservation.reservedAt);
                });
        }
        renderDailyResetWarning();
        renderDailyResetCountdown();
    }

    const cancelConfirmModal = document.querySelector("[data-cancel-confirm-modal]");
    const cancelConfirmRoomEl = cancelConfirmModal?.querySelector("[data-cancel-confirm-room]");
    const cancelConfirmSubmitBtn = cancelConfirmModal?.querySelector("[data-cancel-confirm-submit]");
    const cancelConfirmDismissBtns = cancelConfirmModal
        ? Array.from(cancelConfirmModal.querySelectorAll("[data-cancel-confirm-dismiss]"))
        : [];

    function closeCancelConfirmModal() {
        if (!cancelConfirmModal) return;
        cancelConfirmModal.hidden = true;
    }

    cancelConfirmDismissBtns.forEach((btn) => btn.addEventListener("click", closeCancelConfirmModal));

    if (cancelBtn) {
        cancelBtn.addEventListener("click", () => {
            if (!activeRoomBtn) return;
            if (cancelConfirmRoomEl) {
                const roomName = activeRoomBtn.getAttribute("data-room-name")
                    || activeRoomBtn.querySelector(".room-card__name")?.textContent?.trim()
                    || "this room";
                cancelConfirmRoomEl.textContent = roomName;
            }
            if (cancelConfirmModal) {
                cancelConfirmModal.hidden = false;
            }
        });
    }

    if (cancelConfirmSubmitBtn) {
        cancelConfirmSubmitBtn.addEventListener("click", async () => {
            if (!activeRoomBtn) return;
            const roomId = activeRoomBtn.getAttribute("data-room-id") ?? "";

            if (!liveConnection || liveConnection.state !== signalR.HubConnectionState.Connected) {
                closeCancelConfirmModal();
                if (detailsNoticeEl) detailsNoticeEl.textContent = "Live updates are not connected. Please try again.";
                return;
            }

            cancelConfirmSubmitBtn.disabled = true;
            cancelBtn.disabled = true;
            try {
                await liveConnection.invoke("CancelRoom", roomId);
                closeCancelConfirmModal();
                closeModal();
            } catch (error) {
                console.error("Could not cancel the reservation.", error);
                closeCancelConfirmModal();
                if (detailsNoticeEl) detailsNoticeEl.textContent = error?.message || "Could not cancel the reservation. Please try again.";
            } finally {
                cancelConfirmSubmitBtn.disabled = false;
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

    function isReservationWindowOpen() {
        if (!serverClockSynced) return false;
        const now = getServerNow();
        const minutes = now.getHours() * 60 + now.getMinutes();
        return minutes >= 5 * 60 + 1 && minutes < 21 * 60 + 1;
    }

    function updateReservationAvailability() {
        if (!reserveForm) return;

        const isOpen = isReservationWindowOpen();
        const isSubmitting = reserveForm.dataset.submitting === "true";
        reserveForm.querySelectorAll("input, button[type=submit]").forEach((control) => {
            control.disabled = !isOpen || (control.type === "submit" && isSubmitting);
        });
        if (hoursClosedEl) hoursClosedEl.hidden = isOpen;
    }

    async function refreshDailyResetStatus() {
        const status = await liveConnection.invoke("GetDailyResetStatus");
        const serverNow = Date.parse(status.serverNow);
        const resetAt = Date.parse(status.resetAt);
        if (!Number.isFinite(serverNow) || !Number.isFinite(resetAt)) {
            throw new Error("The daily reset schedule returned an invalid time.");
        }

        serverClockOffsetMs = serverNow - Date.now();
        serverClockSynced = true;
        dailyResetWarningResetAt = new Date(resetAt);
        renderDailyResetWarning();
        renderDailyResetCountdown();
        updateReservationAvailability();
        updateRefreshCountdown();
        scheduleReservationRefresh();
    }

    async function refreshReservations(appendNewLogs = false) {
        const snapshot = await liveConnection.invoke("GetReservations");
        applyReservations(snapshot, appendNewLogs);
    }

    async function startHubConnection() {
        if (liveConnection.state !== signalR.HubConnectionState.Disconnected) return;

        try {
            await liveConnection.start();
        } catch (error) {
            setLiveUpdateStatus("Live updates unavailable; retrying…", "disconnected");
            console.error("Could not connect to the reservation hub.", error);
            window.setTimeout(startHubConnection, 5000);
            return;
        }

        try {
            await refreshReservations();
            await refreshDailyResetStatus();
            await refreshReservationLogs();
        } catch (error) {
            console.error("Could not load dashboard data from the server.", error);
        }
    }

    function updateRefreshCountdown() {
        if (!liveConnection || liveConnection.state !== signalR.HubConnectionState.Connected) return;
        const secondsRemaining = Math.max(0, Math.ceil((nextRefreshAt - (Date.now() + serverClockOffsetMs)) / 1000));
        const minutes = String(Math.floor(secondsRemaining / 60)).padStart(2, "0");
        const seconds = String(secondsRemaining % 60).padStart(2, "0");
        setLiveUpdateStatus(`Next refresh in ${minutes}:${seconds}`, "connected");
    }

    function scheduleReservationRefresh() {
        if (refreshTimeoutId !== null) window.clearTimeout(refreshTimeoutId);

        const serverNow = Date.now() + serverClockOffsetMs;
        nextRefreshAt = (Math.floor(serverNow / refreshIntervalMs) + 1) * refreshIntervalMs;
        updateRefreshCountdown();
        refreshTimeoutId = window.setTimeout(async () => {
            refreshTimeoutId = null;
            syncRoomStatuses();
            syncSummary();
            if (liveConnection && liveConnection.state === signalR.HubConnectionState.Connected) {
                try {
                    await refreshReservations();
                    await refreshDailyResetStatus();
                    await refreshReservationLogs();
                } catch (error) {
                    console.error("Could not reconcile dashboard data with the current time.", error);
                }
            }
            scheduleReservationRefresh();
        }, Math.max(0, nextRefreshAt - (Date.now() + serverClockOffsetMs)));
    }

    syncRoomStatuses();
    syncSummary();

    if (window.signalR) {
        liveConnection = new signalR.HubConnectionBuilder()
            .withUrl("/hubs/rooms")
            .withAutomaticReconnect()
            .build();

        liveConnection.on("RoomReservationsUpdated", (snapshot) => applyReservations(snapshot, true));
        liveConnection.on("DailyResetWarning", () => {
            const now = getServerNow();
            const resetAt = new Date(now);
            resetAt.setHours(21, 0, 0, 0);
            if (resetAt <= now) resetAt.setDate(resetAt.getDate() + 1);
            dailyResetWarningResetAt = resetAt;
            renderDailyResetWarning();
        });
        liveConnection.on("DailyResetCountdown", () => renderDailyResetCountdown());
        liveConnection.on("DailyReset", async (snapshot) => {
            dailyResetWarningResetAt = null;
            renderDailyResetWarning();
            renderDailyResetCountdown();
            applyReservations(snapshot);
            logsListEl?.replaceChildren();
            try {
                await refreshDailyResetStatus();
            } catch (error) {
                console.error("Could not load the next daily reset time.", error);
            }
        });
        liveConnection.onreconnecting((error) => {
            setLiveUpdateStatus("Reconnecting to live updates…", "reconnecting");
            if (error) console.warn("SignalR connection interrupted.", error);
        });
        liveConnection.onreconnected(async () => {
            try {
                await refreshReservations();
                await refreshDailyResetStatus();
                await refreshReservationLogs();
            } catch (error) {
                console.error("Could not refresh dashboard data after reconnecting.", error);
            }
        });
        liveConnection.onclose((error) => {
            setLiveUpdateStatus("Live updates disconnected", "disconnected");
            if (error) console.error("SignalR connection closed.", error);
            window.setTimeout(startHubConnection, 5000);
        });

        setLiveUpdateStatus("Connecting to live updates…", "connecting");
        startHubConnection();
    } else {
        setLiveUpdateStatus("SignalR client failed to load", "disconnected");
        console.error("The local SignalR browser client is unavailable.");
    }

    setInterval(() => {
        syncRoomStatuses();
        syncSummary();
        updateRefreshCountdown();
        updateReservationAvailability();
        renderDailyResetWarning();
        renderDailyResetCountdown();
    }, 1000);
    scheduleReservationRefresh();
})();
