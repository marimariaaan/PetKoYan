/**
 * ============================================================================
 * PetKo'Yan! — Shared Client-Side Script (wwwroot/js/app.js)
 * ============================================================================
 * Keeps interactive UI enhancements clean and unobtrusive across all MVC Views:
 *   1. Loading splash screen progress bar animation
 *   2. Auth page toggles (Admin Access checkbox, Forgot Password, live @username CTA)
 *   3. Topbar Global Search (queries GET /Search/Query?q=...)
 *   4. Shared Confirmation Modal for destructive or important form submissions
 *   5. Auto-submitting photo upload inputs
 *   6. Supply Checklist status dropdown menus
 *   7. Auto-dismissing Toast notification banners
 * ============================================================================
 */

(function () {
    "use strict";

    // ------------------------------------------------------------------------
    // 1. Loading Splash Screen (/Home/Loading)
    // ------------------------------------------------------------------------
    const loadingCloud = document.querySelector("[data-loading-redirect]");
    if (loadingCloud) {
        const nextUrl = loadingCloud.getAttribute("data-loading-redirect") || "/Auth";
        const fill = document.getElementById("loading-progress-fill");
        const label = document.getElementById("loading-progress-label");
        const track = document.getElementById("loading-progress-track");

        let progress = 0;
        const timer = window.setInterval(() => {
            progress = Math.min(100, progress + 5);
            if (fill) fill.style.width = `${progress}%`;
            if (label) label.textContent = `${progress}%`;
            if (track) track.setAttribute("aria-label", `Loading ${progress}%`);

            if (progress >= 100) {
                window.clearInterval(timer);
                window.setTimeout(() => {
                    window.location.href = nextUrl;
                }, 260);
            }
        }, 55);
    }

    // ------------------------------------------------------------------------
    // 2. Auth Page Enhancements (/Auth)
    // ------------------------------------------------------------------------
    const adminCheckbox = document.getElementById("admin-access-checkbox");
    const userLoginForm = document.getElementById("user-login-form");
    const adminLoginForm = document.getElementById("admin-login-form");

    if (adminCheckbox && userLoginForm && adminLoginForm) {
        adminCheckbox.addEventListener("change", () => {
            const isAdmin = adminCheckbox.checked;
            userLoginForm.classList.toggle("hidden", isAdmin);
            adminLoginForm.classList.toggle("hidden", !isAdmin);
        });
    }

    // Dynamic button label preview: "Log In as @username" / "Create @username"
    document.querySelectorAll("[data-cta-username]").forEach((input) => {
        const targetId = input.getAttribute("data-cta-username");
        const prefix = input.getAttribute("data-cta-prefix") || "";
        const target = targetId ? document.getElementById(targetId) : null;
        if (!target) return;

        input.addEventListener("input", () => {
            const val = input.value.trim() || "username";
            target.textContent = `${prefix}${val}`;
        });
    });

    // Forgot Password button copies the email field and posts to /Auth/ForgotPassword
    const forgotBtn = document.getElementById("forgot-password-btn");
    const forgotForm = document.getElementById("forgot-password-form");
    const forgotEmail = document.getElementById("forgot-password-email");
    const loginEmail = document.getElementById("login-email-input");

    if (forgotBtn && forgotForm && forgotEmail) {
        forgotBtn.addEventListener("click", () => {
            forgotEmail.value = loginEmail ? loginEmail.value.trim() : "";
            forgotForm.submit();
        });
    }

    // ------------------------------------------------------------------------
    // 3. Topbar Global Search (GET /Search/Query?q=...)
    // ------------------------------------------------------------------------
    const searchBox = document.getElementById("global-search-box");
    const searchInput = document.getElementById("global-search-input");
    const searchClear = document.getElementById("global-search-clear");
    const searchResults = document.getElementById("global-search-results");
    let closeGlobalSearch = () => {};

    if (searchBox && searchInput && searchResults) {
        let debounceTimer = null;
        let activeAbortController = null;

        const categoryOrder = ["Pets", "Health Records", "Supplies", "Places"];

        const categoryIcons = {
            "Pets": `<svg class="icon" width="16" height="16" viewBox="0 0 24 24" aria-hidden="true"><ellipse cx="8" cy="7" rx="2.3" ry="3"/><ellipse cx="16" cy="7" rx="2.3" ry="3"/><ellipse cx="4.5" cy="12" rx="2" ry="2.7"/><ellipse cx="19.5" cy="12" rx="2" ry="2.7"/><path d="M7 18c0-3 2.2-5 5-5s5 2 5 5c0 2-1.8 3-5 3s-5-1-5-3Z"/></svg>`,
            "Health Records": `<svg class="icon" width="16" height="16" viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="5" width="18" height="16" rx="3"/><path d="M7 3v4M17 3v4M3 10h18"/></svg>`,
            "Supplies": `<svg class="icon" width="16" height="16" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 8h14l-1 13H6L5 8Z"/><path d="M9 9V6a3 3 0 0 1 6 0v3"/></svg>`,
            "Places": `<svg class="icon" width="16" height="16" viewBox="0 0 24 24" aria-hidden="true"><path d="M20 10c0 5-8 11-8 11S4 15 4 10a8 8 0 1 1 16 0Z"/><circle cx="12" cy="10" r="2.5"/></svg>`
        };

        const categoryToneClass = {
            "Pets": "passport",
            "Health Records": "health",
            "Supplies": "supplies",
            "Places": "places"
        };

        function cancelPendingSearch() {
            if (debounceTimer !== null) {
                window.clearTimeout(debounceTimer);
                debounceTimer = null;
            }
            if (activeAbortController) {
                activeAbortController.abort();
                activeAbortController = null;
            }
        }

        function updateClearButton() {
            if (!searchClear) return;
            const hasText = searchInput.value.length > 0;
            searchClear.classList.toggle("hidden", !hasText);
        }

        function hideResults() {
            searchResults.classList.add("hidden");
            searchResults.innerHTML = "";
            searchInput.setAttribute("aria-expanded", "false");
        }

        closeGlobalSearch = () => {
            cancelPendingSearch();
            hideResults();
        };

        function escapeHtml(text) {
            const div = document.createElement("div");
            div.textContent = text || "";
            return div.innerHTML;
        }

        function renderResults(items, queryText) {
            if (!items || items.length === 0) {
                searchResults.innerHTML = `
                    <div class="mvc-search-empty" role="status">
                        <strong>No results found</strong>
                        <small>No matching pets, health records, supplies, or places for “${escapeHtml(queryText)}”.</small>
                    </div>
                `;
                searchResults.classList.remove("hidden");
                searchInput.setAttribute("aria-expanded", "true");
                return;
            }

            const grouped = new Map();
            for (const item of items) {
                const key = item.category || "Other";
                if (!grouped.has(key)) grouped.set(key, []);
                grouped.get(key).push(item);
            }

            const orderedCategories = [
                ...categoryOrder.filter((cat) => grouped.has(cat)),
                ...Array.from(grouped.keys()).filter((cat) => !categoryOrder.includes(cat))
            ];

            searchResults.innerHTML = orderedCategories.map((category) => {
                const groupItems = grouped.get(category) || [];
                const tone = categoryToneClass[category] || "passport";
                const iconSvg = categoryIcons[category] || categoryIcons["Pets"];

                const rowsHtml = groupItems.map((item) => `
                    <a class="mvc-search-result-link" href="${escapeHtml(item.targetUrl)}" role="option" data-search-link>
                        <span class="search-result-icon ${tone}" aria-hidden="true">${iconSvg}</span>
                        <span>
                            <strong>${escapeHtml(item.title)}</strong>
                            <small>${escapeHtml(item.detail)}</small>
                        </span>
                        <em>${escapeHtml(category)}</em>
                    </a>
                `).join("");

                return `
                    <div class="mvc-search-group" role="group" aria-label="${escapeHtml(category)}">
                        <div class="mvc-search-group-header">
                            <span>${escapeHtml(category)}</span>
                            <span class="mvc-search-group-count">${groupItems.length}</span>
                        </div>
                        ${rowsHtml}
                    </div>
                `;
            }).join("");

            searchResults.classList.remove("hidden");
            searchInput.setAttribute("aria-expanded", "true");
        }

        function scheduleSearch() {
            cancelPendingSearch();
            updateClearButton();

            const q = searchInput.value.trim();
            if (!q) {
                hideResults();
                return;
            }

            debounceTimer = window.setTimeout(async () => {
                debounceTimer = null;
                activeAbortController = new AbortController();
                const signal = activeAbortController.signal;

                try {
                    const res = await fetch(`/Search/Query?q=${encodeURIComponent(q)}`, {
                        headers: { "Accept": "application/json" },
                        signal
                    });
                    if (!res.ok || signal.aborted) return;
                    const data = await res.json();
                    if (signal.aborted) return;
                    renderResults(data, q);
                } catch (err) {
                    if (err && err.name === "AbortError") return;
                }
            }, 260);
        }

        searchInput.addEventListener("input", scheduleSearch);
        searchInput.addEventListener("focus", () => {
            if (searchInput.value.trim() && searchResults.innerHTML.trim() === "") {
                scheduleSearch();
            }
        });

        searchResults.addEventListener("click", (e) => {
            if (e.target.closest("[data-search-link]")) {
                closeGlobalSearch();
            }
        });

        if (searchClear) {
            searchClear.addEventListener("click", () => {
                searchInput.value = "";
                updateClearButton();
                closeGlobalSearch();
                searchInput.focus();
            });
        }

        document.addEventListener("click", (e) => {
            if (!searchBox.contains(e.target)) {
                closeGlobalSearch();
            }
        });

        window.addEventListener("beforeunload", cancelPendingSearch);
        updateClearButton();
    }

    // ------------------------------------------------------------------------
    // 4. Shared Reusable Confirmation Modal (_AppShellLayout.cshtml)
    // ------------------------------------------------------------------------
    const confirmModal = document.getElementById("mvc-confirm-modal");
    const confirmTitle = document.getElementById("mvc-confirm-title");
    const confirmMessage = document.getElementById("mvc-confirm-message");
    const confirmOkBtn = document.getElementById("mvc-confirm-ok");
    const confirmCancelBtn = document.getElementById("mvc-confirm-cancel");
    let pendingForm = null;

    function closeConfirmModal() {
        if (!confirmModal) return;
        confirmModal.classList.add("hidden");
        pendingForm = null;
    }

    if (confirmModal && confirmOkBtn && confirmCancelBtn) {
        document.addEventListener("click", (e) => {
            const trigger = e.target.closest("[data-confirm-form]");
            if (!trigger || trigger.disabled) return;

            const formId = trigger.getAttribute("data-confirm-form");
            const form = formId ? document.getElementById(formId) : null;
            if (!form) return;

            // Validate HTML5 required/minlength fields before showing confirmation
            if (typeof form.reportValidity === "function" && !form.reportValidity()) {
                return;
            }

            pendingForm = form;
            if (confirmTitle) confirmTitle.textContent = trigger.getAttribute("data-confirm-title") || "Are you sure?";
            if (confirmMessage) confirmMessage.textContent = trigger.getAttribute("data-confirm-message") || "";
            confirmOkBtn.textContent = trigger.getAttribute("data-confirm-ok") || "Confirm";
            confirmCancelBtn.textContent = trigger.getAttribute("data-confirm-cancel") || "Cancel";

            const isDestructive = trigger.getAttribute("data-confirm-destructive") === "true";
            confirmOkBtn.classList.toggle("delete-confirmation", isDestructive);
            confirmOkBtn.classList.toggle("save-confirmation", !isDestructive);

            confirmModal.classList.remove("hidden");
        });

        confirmOkBtn.addEventListener("click", () => {
            if (pendingForm) {
                const formToSubmit = pendingForm;
                closeConfirmModal();
                formToSubmit.submit();
            }
        });

        confirmCancelBtn.addEventListener("click", closeConfirmModal);
        confirmModal.addEventListener("click", (e) => {
            if (e.target === confirmModal) closeConfirmModal();
        });
    }

    // ------------------------------------------------------------------------
    // 5. Auto-Submitting Photo Upload Inputs (Passport & Account)
    // ------------------------------------------------------------------------
    function copyPetDetailsToPhotoForm(form) {
        if (form.id !== "pet-photo-form") return;

        const editForm = document.getElementById("pet-edit-form");
        if (!editForm) return;

        editForm.querySelectorAll("input[name], textarea[name]").forEach((source) => {
            if (source.type === "hidden") return;

            let target = Array.from(form.elements).find(
                (element) => element.dataset.petDetail === source.name
            );

            if (!target) {
                target = document.createElement("input");
                target.type = "hidden";
                target.dataset.petDetail = source.name;
                form.appendChild(target);
            }

            target.name = `petDetails.${source.name}`;
            target.value = source.value;
        });
    }

    document.querySelectorAll("[data-auto-submit]").forEach((fileInput) => {
        fileInput.addEventListener("change", () => {
            if (!fileInput.files || fileInput.files.length === 0) return;
            const formId = fileInput.getAttribute("data-auto-submit");
            const form = formId ? document.getElementById(formId) : fileInput.closest("form");
            if (form) {
                copyPetDetailsToPhotoForm(form);
                form.submit();
            }
        });
    });

    // ------------------------------------------------------------------------
    // 6. Supply Checklist Status Dropdown Menus (/Supplies)
    // ------------------------------------------------------------------------
    function closeAllSupplyMenus() {
        document.querySelectorAll("[data-supply-row]").forEach((row) => {
            row.classList.remove("menu-open");
            const btn = row.querySelector("[data-status-toggle]");
            const menu = row.querySelector("[data-status-menu]");
            if (btn) btn.setAttribute("aria-expanded", "false");
            if (menu) menu.classList.add("hidden");
        });
    }

    document.addEventListener("click", (e) => {
        const toggle = e.target.closest("[data-status-toggle]");
        if (toggle) {
            const row = toggle.closest("[data-supply-row]");
            const menu = row ? row.querySelector("[data-status-menu]") : null;
            const wasOpen = menu && !menu.classList.contains("hidden");

            closeAllSupplyMenus();
            if (!wasOpen && row && menu) {
                row.classList.add("menu-open");
                menu.classList.remove("hidden");
                toggle.setAttribute("aria-expanded", "true");
            }
            return;
        }

        if (!e.target.closest("[data-status-menu]")) {
            closeAllSupplyMenus();
        }
    });

    document.addEventListener("keydown", (e) => {
        if (e.key === "Escape") {
            closeGlobalSearch();
            closeAllSupplyMenus();
            closeConfirmModal();
        }
    });

    // ------------------------------------------------------------------------
    // 7. Auto-Dismissing Toast Notifications
    // ------------------------------------------------------------------------
    document.querySelectorAll(".mvc-toast").forEach((toast) => {
        const dismiss = () => toast.remove();
        const closeBtn = toast.querySelector("[data-dismiss-toast]");
        if (closeBtn) closeBtn.addEventListener("click", dismiss);

        const timeout = parseInt(toast.getAttribute("data-auto-dismiss") || "4000", 10);
        if (timeout > 0) {
            window.setTimeout(dismiss, timeout);
        }
    });

    // ------------------------------------------------------------------------
    // 8. Two-Phase Midpoint 3D Card Flip Controller (Dashboard & Pet Passport)
    // ------------------------------------------------------------------------
    class CardFlipController {
        constructor(options) {
            this._triggerRoot = document.querySelector(options.triggerRootSelector);
            this._wrapperSelector = options.wrapperSelector;
            this._surfaceSelector = options.surfaceSelector;
            this._syncSelectors = options.syncSelectors || [];
            this._phaseDurationMs = options.phaseDurationMs || 200;
            this._isFlipping = false;
            this._flipDirection = "next";

            this._flipClasses = [
                "flip-idle",
                "card-flip-out-next",
                "card-flip-in-next",
                "card-flip-out-previous",
                "card-flip-in-previous"
            ];

            if (this._triggerRoot) {
                this._triggerRoot.addEventListener("click", (e) => this._handleClick(e));
            }
        }

        _handleClick(e) {
            const link = e.target.closest("[data-book-flip-dir]");
            if (!link) return;

            e.preventDefault();
            if (this._isFlipping) return;

            const direction = link.dataset.bookFlipDir === "previous" ? "previous" : "next";
            this.navigateWithFlipAsync(link.href, direction);
        }

        _waitForAnimation(element) {
            return new Promise((resolve) => {
                let settled = false;
                const finish = () => {
                    if (settled) return;
                    settled = true;
                    element.removeEventListener("animationend", onEnd);
                    resolve();
                };
                const onEnd = (ev) => {
                    if (ev.target === element) finish();
                };
                element.addEventListener("animationend", onEnd);
                window.setTimeout(finish, this._phaseDurationMs + 90);
            });
        }

        async _preloadImages(container) {
            const images = Array.from(container.querySelectorAll("img"));
            await Promise.all(
                images.map((img) => {
                    const src = img.getAttribute("src");
                    if (!src) return Promise.resolve();
                    const preloader = new Image();
                    preloader.src = src;
                    if (typeof preloader.decode === "function") {
                        return preloader.decode().catch(() => {});
                    }
                    return Promise.resolve();
                })
            );
        }

        async _fetchNextDocument(targetUrl) {
            const response = await fetch(targetUrl, {
                credentials: "same-origin",
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            if (!response.ok) return null;

            const html = await response.text();
            const parsed = new DOMParser().parseFromString(html, "text/html");
            const nextSurface = parsed.querySelector(this._surfaceSelector);
            if (!nextSurface) return null;

            await this._preloadImages(nextSurface);
            return { parsed, nextSurface };
        }

        async navigateWithFlipAsync(targetUrl, direction) {
            if (this._isFlipping) return;

            const wrapper = document.querySelector(this._wrapperSelector);
            const surface = document.querySelector(this._surfaceSelector);
            if (!wrapper || !surface) {
                window.location.href = targetUrl;
                return;
            }

            this._isFlipping = true;
            this._flipDirection = direction;

            // Lock outer wrapper min-height so neighboring grid widgets never jump or shift
            wrapper.style.minHeight = `${wrapper.offsetHeight}px`;

            const outClass = direction === "previous" ? "card-flip-out-previous" : "card-flip-out-next";
            const inClass = direction === "previous" ? "card-flip-in-previous" : "card-flip-in-next";

            try {
                // Phase 1 (Flip Out): rotate current card 0deg -> +-90deg while fetching next pet
                surface.classList.remove(...this._flipClasses);
                void surface.offsetWidth;
                surface.classList.add(outClass);

                const [nextData] = await Promise.all([
                    this._fetchNextDocument(targetUrl),
                    this._waitForAnimation(surface)
                ]);

                if (!nextData) {
                    window.location.href = targetUrl;
                    return;
                }

                // Midpoint Swap (held edge-on at +-90deg with animation-fill-mode: forwards):
                // swap card DOM & companion widgets, then synchronously start Phase 2 before paint
                surface.innerHTML = nextData.nextSurface.innerHTML;

                for (const selector of this._syncSelectors) {
                    const currentEl = document.querySelector(selector);
                    const nextEl = nextData.parsed.querySelector(selector);
                    if (currentEl && nextEl) {
                        currentEl.replaceWith(nextEl);
                    }
                }

                window.history.replaceState({}, "", targetUrl);

                // Phase 2 (Flip In): rotate new card -+90deg -> 0deg smoothly
                surface.classList.remove(outClass);
                void surface.offsetWidth;
                surface.classList.add(inClass);

                await this._waitForAnimation(surface);

                surface.classList.remove(...this._flipClasses);
                surface.classList.add("flip-idle");
            } catch {
                window.location.href = targetUrl;
            } finally {
                wrapper.style.minHeight = "";
                this._isFlipping = false;
            }
        }
    }

    // Dashboard Pet Passport Card Flip
    new CardFlipController({
        triggerRootSelector: "#dashboard-passport-flipper",
        wrapperSelector: ".passport-stack",
        surfaceSelector: "#dashboard-passport-flipper",
        syncSelectors: [".overview-grid .calendar-card", ".overview-grid .vaccine-card"],
        phaseDurationMs: 200
    });

    // Pet Passport Page Card Flip (active when not in edit mode)
    new CardFlipController({
        triggerRootSelector: ".passport-column",
        wrapperSelector: "#passport-card-stage",
        surfaceSelector: "#passport-card-flipper",
        syncSelectors: [".pet-pager", "#health-record"],
        phaseDurationMs: 200
    });

    // ------------------------------------------------------------------------
    // 8. Topbar Vaccination Notification Bell Dropdown
    // ------------------------------------------------------------------------
    const bellWrap = document.getElementById("notif-bell-wrap");
    const bellBtn = document.getElementById("notif-bell-btn");
    const bellPanel = document.getElementById("notif-bell-panel");

    function closeBellPanel() {
        if (!bellPanel || !bellBtn) return;
        bellPanel.classList.add("hidden");
        bellBtn.setAttribute("aria-expanded", "false");
    }

    if (bellBtn && bellPanel) {
        bellBtn.addEventListener("click", (e) => {
            e.stopPropagation();
            const willOpen = bellPanel.classList.contains("hidden");
            bellPanel.classList.toggle("hidden", !willOpen);
            bellBtn.setAttribute("aria-expanded", willOpen ? "true" : "false");
        });

        document.addEventListener("click", (e) => {
            if (bellWrap && !bellWrap.contains(e.target)) {
                closeBellPanel();
            }
        });
    }

    // ------------------------------------------------------------------------
    // 9. Vaccine Sticker Lightbox Modal + Auto-Submit Scan/Upload Inputs
    // ------------------------------------------------------------------------
    const stickerModal = document.getElementById("sticker-lightbox-modal");
    const stickerImg = document.getElementById("sticker-lightbox-img");
    const stickerTitle = document.getElementById("sticker-lightbox-title");
    const stickerClose = document.getElementById("sticker-lightbox-close");

    function closeStickerModal() {
        if (!stickerModal) return;
        stickerModal.classList.add("hidden");
        if (stickerImg) stickerImg.removeAttribute("src");
    }

    if (stickerClose && stickerModal) {
        stickerClose.addEventListener("click", closeStickerModal);
        stickerModal.addEventListener("click", (e) => {
            if (e.target === stickerModal) closeStickerModal();
        });
    }

    document.addEventListener("keydown", (e) => {
        if (e.key === "Escape") {
            closeBellPanel();
            closeStickerModal();
            closeStickerStudio();
        }
    });

    // ------------------------------------------------------------------------
    // 10. Sticker Studio: Live Camera (2.4:1 Sticker Frame) + Interactive Cropper
    // ------------------------------------------------------------------------
    const studioModal = document.getElementById("sticker-studio-modal");
    const studioTitle = document.getElementById("sticker-studio-title");
    const studioSub = document.getElementById("sticker-studio-sub");
    const studioError = document.getElementById("sticker-studio-error");
    const studioClose = document.getElementById("sticker-studio-close");
    const cameraStage = document.getElementById("sticker-camera-stage");
    const cameraVideo = document.getElementById("sticker-camera-video");
    const guideFrame = document.getElementById("sticker-guide-frame");
    const guideLabel = document.getElementById("sticker-guide-label");
    const captureBtn = document.getElementById("sticker-capture-btn");
    const switchUploadBtn = document.getElementById("sticker-switch-upload-btn");
    const cropStage = document.getElementById("sticker-crop-stage");
    const cropCanvas = document.getElementById("sticker-crop-canvas");
    const zoomRange = document.getElementById("sticker-zoom-range");
    const rotateBtn = document.getElementById("sticker-rotate-btn");
    const saveCropBtn = document.getElementById("sticker-save-crop-btn");
    const retakeBtn = document.getElementById("sticker-retake-btn");
    const studioFileInput = document.getElementById("sticker-studio-file-input");
    const studioTokenForm = document.getElementById("sticker-studio-token-form");
    const presetTabs = document.querySelectorAll("[data-sticker-preset]");

    const STICKER_PRESETS = {
        sticker: { width: 720, height: 300, label: "Place vaccine sticker here" },
        certificate: { width: 960, height: 720, label: "Place certificate of vaccination here" }
    };

    const studioState = {
        recordId: "",
        petIndex: "0",
        returnToEdit: "true",
        recordName: "Vaccine Proof",
        entryMode: "camera", // "camera" | "upload"
        preset: "sticker",   // "sticker" (2.4:1) | "certificate" (4:3)
        stream: null,
        image: null,
        rotationDeg: 0,
        zoom: 1,
        offsetX: 0,
        offsetY: 0,
        dragging: false,
        dragStartX: 0,
        dragStartY: 0,
        dragOriginX: 0,
        dragOriginY: 0
    };

    function applyStudioPreset(presetKey) {
        const key = STICKER_PRESETS[presetKey] ? presetKey : "sticker";
        studioState.preset = key;
        const cfg = STICKER_PRESETS[key];
        const isCert = key === "certificate";

        presetTabs.forEach((tab) => {
            const active = tab.getAttribute("data-sticker-preset") === key;
            tab.classList.toggle("active", active);
            tab.setAttribute("aria-selected", active ? "true" : "false");
        });

        if (guideFrame) guideFrame.classList.toggle("is-certificate", isCert);
        if (guideLabel) guideLabel.textContent = cfg.label;
        if (cropCanvas) {
            cropCanvas.width = cfg.width;
            cropCanvas.height = cfg.height;
            cropCanvas.classList.toggle("is-certificate", isCert);
        }

        studioState.offsetX = 0;
        studioState.offsetY = 0;
        if (studioState.image) {
            renderCropCanvas();
        }
    }

    presetTabs.forEach((tab) => {
        tab.addEventListener("click", () => {
            applyStudioPreset(tab.getAttribute("data-sticker-preset") || "sticker");
        });
    });

    function showStudioError(msg) {
        if (!studioError) return;
        if (!msg) {
            studioError.textContent = "";
            studioError.classList.add("hidden");
        } else {
            studioError.textContent = msg;
            studioError.classList.remove("hidden");
        }
    }

    function stopCameraStream() {
        if (studioState.stream) {
            studioState.stream.getTracks().forEach((t) => t.stop());
            studioState.stream = null;
        }
        if (cameraVideo) {
            cameraVideo.srcObject = null;
        }
    }

    function closeStickerStudio() {
        stopCameraStream();
        if (studioModal) studioModal.classList.add("hidden");
        if (cameraStage) cameraStage.classList.add("hidden");
        if (cropStage) cropStage.classList.add("hidden");
        showStudioError("");
    }

    function getBaseCoverScale(img, rotDeg, canvasW, canvasH) {
        const swapped = rotDeg % 180 !== 0;
        const iw = swapped ? img.naturalHeight || img.height : img.naturalWidth || img.width;
        const ih = swapped ? img.naturalWidth || img.width : img.naturalHeight || img.height;
        return Math.max(canvasW / iw, canvasH / ih);
    }

    function clampCropOffsets() {
        if (!studioState.image || !cropCanvas) return;
        const cw = cropCanvas.width;
        const ch = cropCanvas.height;
        const img = studioState.image;
        const swapped = studioState.rotationDeg % 180 !== 0;
        const iw = swapped ? img.naturalHeight || img.height : img.naturalWidth || img.width;
        const ih = swapped ? img.naturalWidth || img.width : img.naturalHeight || img.height;
        const scale = getBaseCoverScale(img, studioState.rotationDeg, cw, ch) * studioState.zoom;
        const maxX = Math.max(0, (iw * scale - cw) / 2);
        const maxY = Math.max(0, (ih * scale - ch) / 2);
        studioState.offsetX = Math.max(-maxX, Math.min(maxX, studioState.offsetX));
        studioState.offsetY = Math.max(-maxY, Math.min(maxY, studioState.offsetY));
    }

    function renderCropCanvas() {
        if (!cropCanvas || !studioState.image) return;
        const ctx = cropCanvas.getContext("2d");
        if (!ctx) return;

        clampCropOffsets();
        const cw = cropCanvas.width;
        const ch = cropCanvas.height;
        const img = studioState.image;
        const scale = getBaseCoverScale(img, studioState.rotationDeg, cw, ch) * studioState.zoom;

        ctx.clearRect(0, 0, cw, ch);
        ctx.fillStyle = "#ffffff";
        ctx.fillRect(0, 0, cw, ch);

        ctx.save();
        ctx.translate(cw / 2 + studioState.offsetX, ch / 2 + studioState.offsetY);
        ctx.rotate((studioState.rotationDeg * Math.PI) / 180);
        ctx.scale(scale, scale);
        ctx.drawImage(img, -(img.naturalWidth || img.width) / 2, -(img.naturalHeight || img.height) / 2);
        ctx.restore();
    }

    function enterCropMode(img, subtitle) {
        stopCameraStream();
        studioState.image = img;
        studioState.rotationDeg = 0;
        studioState.zoom = 1;
        studioState.offsetX = 0;
        studioState.offsetY = 0;
        if (zoomRange) zoomRange.value = "1";

        showStudioError("");
        if (studioTitle) studioTitle.textContent = `Cut Sticker — ${studioState.recordName}`;
        if (studioSub) studioSub.textContent = subtitle || "Drag and zoom to cut your photo to sticker size";
        if (cameraStage) cameraStage.classList.add("hidden");
        if (cropStage) cropStage.classList.remove("hidden");
        if (studioModal) studioModal.classList.remove("hidden");
        renderCropCanvas();
    }

    async function startCameraMode() {
        if (!studioModal || !cameraStage || !cameraVideo) return;
        showStudioError("");
        if (studioTitle) studioTitle.textContent = `Scan Sticker — ${studioState.recordName}`;
        if (studioSub) studioSub.textContent = "Align the vaccine sticker inside the frame";
        if (cropStage) cropStage.classList.add("hidden");
        cameraStage.classList.remove("hidden");
        studioModal.classList.remove("hidden");

        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            showStudioError("Live camera isn't available in this browser context (requires localhost or HTTPS). Use 'Upload Photo Instead' below to cut an existing photo.");
            return;
        }

        stopCameraStream();
        try {
            let stream;
            try {
                stream = await navigator.mediaDevices.getUserMedia({
                    video: { facingMode: { ideal: "environment" }, width: { ideal: 1280 }, height: { ideal: 720 } },
                    audio: false
                });
            } catch {
                stream = await navigator.mediaDevices.getUserMedia({ video: true, audio: false });
            }
            studioState.stream = stream;
            cameraVideo.srcObject = stream;
            await cameraVideo.play();
        } catch {
            showStudioError("Camera permission was denied or no camera was detected. Click 'Upload Photo Instead' to select and cut a photo.");
        }
    }

    if (studioClose) {
        studioClose.addEventListener("click", closeStickerStudio);
    }

    if (studioModal) {
        studioModal.addEventListener("click", (e) => {
            if (e.target === studioModal) closeStickerStudio();
        });
    }

    if (switchUploadBtn && studioFileInput) {
        switchUploadBtn.addEventListener("click", () => {
            studioState.entryMode = "upload";
            studioFileInput.value = "";
            studioFileInput.click();
        });
    }

    if (captureBtn && cameraVideo) {
        captureBtn.addEventListener("click", () => {
            if (!cameraVideo.videoWidth || !cameraVideo.videoHeight) {
                showStudioError("Camera is still starting — please wait a second or upload a photo instead.");
                return;
            }
            // Capture the live video frame, pre-centered on the active sticker or certificate frame
            const vw = cameraVideo.videoWidth;
            const vh = cameraVideo.videoHeight;
            const cfg = STICKER_PRESETS[studioState.preset] || STICKER_PRESETS.sticker;
            const targetRatio = cfg.width / cfg.height;
            let cropW = vw * 0.88;
            let cropH = cropW / targetRatio;
            if (cropH > vh * 0.88) {
                cropH = vh * 0.88;
                cropW = cropH * targetRatio;
            }
            const sx = (vw - cropW) / 2;
            const sy = (vh - cropH) / 2;

            const snap = document.createElement("canvas");
            snap.width = Math.round(cropW);
            snap.height = Math.round(cropH);
            const sctx = snap.getContext("2d");
            if (!sctx) return;
            sctx.drawImage(cameraVideo, sx, sy, cropW, cropH, 0, 0, snap.width, snap.height);

            const img = new Image();
            img.onload = () => enterCropMode(img, "Fine-tune your captured sticker, then save");
            img.src = snap.toDataURL("image/jpeg", 0.95);
        });
    }

    if (studioFileInput) {
        studioFileInput.addEventListener("change", () => {
            const file = studioFileInput.files && studioFileInput.files[0];
            if (!file) return;
            const reader = new FileReader();
            reader.onload = () => {
                const img = new Image();
                img.onload = () => enterCropMode(img, "Drag, zoom, or rotate to cut the sticker cleanly");
                img.onerror = () => showStudioError("Could not read that image file. Please choose a JPG, PNG, or WebP photo.");
                img.src = String(reader.result || "");
            };
            reader.readAsDataURL(file);
        });
    }

    if (zoomRange) {
        zoomRange.addEventListener("input", () => {
            studioState.zoom = parseFloat(zoomRange.value) || 1;
            renderCropCanvas();
        });
    }

    if (rotateBtn) {
        rotateBtn.addEventListener("click", () => {
            studioState.rotationDeg = (studioState.rotationDeg + 90) % 360;
            studioState.offsetX = 0;
            studioState.offsetY = 0;
            renderCropCanvas();
        });
    }

    if (retakeBtn) {
        retakeBtn.addEventListener("click", () => {
            if (studioState.entryMode === "camera") {
                startCameraMode();
            } else if (studioFileInput) {
                studioFileInput.value = "";
                studioFileInput.click();
            }
        });
    }

    if (cropCanvas) {
        cropCanvas.addEventListener("pointerdown", (e) => {
            studioState.dragging = true;
            studioState.dragStartX = e.clientX;
            studioState.dragStartY = e.clientY;
            studioState.dragOriginX = studioState.offsetX;
            studioState.dragOriginY = studioState.offsetY;
            cropCanvas.setPointerCapture(e.pointerId);
        });

        cropCanvas.addEventListener("pointermove", (e) => {
            if (!studioState.dragging) return;
            const rect = cropCanvas.getBoundingClientRect();
            const scaleX = cropCanvas.width / (rect.width || 1);
            const scaleY = cropCanvas.height / (rect.height || 1);
            studioState.offsetX = studioState.dragOriginX + (e.clientX - studioState.dragStartX) * scaleX;
            studioState.offsetY = studioState.dragOriginY + (e.clientY - studioState.dragStartY) * scaleY;
            renderCropCanvas();
        });

        const endDrag = () => { studioState.dragging = false; };
        cropCanvas.addEventListener("pointerup", endDrag);
        cropCanvas.addEventListener("pointercancel", endDrag);
    }

    if (saveCropBtn && cropCanvas) {
        saveCropBtn.addEventListener("click", () => {
            if (!studioState.image || !studioState.recordId) return;
            saveCropBtn.disabled = true;
            showStudioError("");

            cropCanvas.toBlob(async (blob) => {
                if (!blob) {
                    saveCropBtn.disabled = false;
                    showStudioError("Could not prepare cropped sticker image.");
                    return;
                }

                try {
                    const tokenInput = studioTokenForm
                        ? studioTokenForm.querySelector('input[name="__RequestVerificationToken"]')
                        : null;
                    const fd = new FormData();
                    if (tokenInput) fd.append("__RequestVerificationToken", tokenInput.value);
                    fd.append("recordId", studioState.recordId);
                    fd.append("petIndex", studioState.petIndex);
                    fd.append("returnToEdit", studioState.returnToEdit);
                    fd.append("stickerPhoto", blob, `sticker-${studioState.recordId}.jpg`);

                    const resp = await fetch("/Passport/UploadSticker", {
                        method: "POST",
                        headers: { "X-Requested-With": "XMLHttpRequest" },
                        body: fd
                    });

                    if (!resp.ok) {
                        let errMsg = "Could not save sticker photo.";
                        try {
                            const data = await resp.json();
                            if (data && data.error) errMsg = data.error;
                        } catch { /* ignore */ }
                        showStudioError(errMsg);
                        saveCropBtn.disabled = false;
                        return;
                    }

                    closeStickerStudio();
                    window.location.reload();
                } catch {
                    showStudioError("Network error while saving sticker. Please try again.");
                    saveCropBtn.disabled = false;
                }
            }, "image/jpeg", 0.92);
        });
    }

    // Event delegation so handlers keep working after 3D Pet Passport card flips
    document.addEventListener("click", (e) => {
        const camBtn = e.target.closest("[data-sticker-open-camera]");
        if (camBtn) {
            e.preventDefault();
            studioState.recordId = camBtn.getAttribute("data-record-id") || "";
            studioState.petIndex = camBtn.getAttribute("data-pet-index") || "0";
            studioState.returnToEdit = camBtn.getAttribute("data-return-edit") || "true";
            studioState.recordName = camBtn.getAttribute("data-record-name") || "Vaccine Sticker";
            studioState.entryMode = "camera";
            startCameraMode();
            return;
        }

        const upBtn = e.target.closest("[data-sticker-open-upload]");
        if (upBtn && studioFileInput) {
            e.preventDefault();
            studioState.recordId = upBtn.getAttribute("data-record-id") || "";
            studioState.petIndex = upBtn.getAttribute("data-pet-index") || "0";
            studioState.returnToEdit = upBtn.getAttribute("data-return-edit") || "true";
            studioState.recordName = upBtn.getAttribute("data-record-name") || "Vaccine Sticker";
            studioState.entryMode = "upload";
            studioFileInput.value = "";
            studioFileInput.click();
            return;
        }

        const previewBtn = e.target.closest("[data-sticker-preview]");
        if (previewBtn && stickerModal && stickerImg) {
            e.preventDefault();
            stickerImg.src = previewBtn.getAttribute("data-sticker-preview") || "";
            if (stickerTitle) {
                stickerTitle.textContent = previewBtn.getAttribute("data-sticker-title") || "Vaccine Sticker";
            }
            stickerModal.classList.remove("hidden");
            return;
        }

        const boosterToggle = e.target.closest("[data-booster-toggle]");
        if (boosterToggle) {
            e.preventDefault();
            const targetId = boosterToggle.getAttribute("data-booster-toggle");
            const panel = targetId ? document.getElementById(targetId) : null;
            if (!panel) return;
            const willShow = panel.classList.contains("hidden");
            panel.classList.toggle("hidden", !willShow);
            document
                .querySelectorAll(`[data-booster-toggle="${targetId}"]`)
                .forEach((btn) => btn.setAttribute("aria-expanded", willShow ? "true" : "false"));
            return;
        }

        // Health Record category / status filter pills (delegated so 3D card flips preserve behavior)
        const catBtn = e.target.closest("[data-filter-category]");
        const statBtn = e.target.closest("[data-filter-status]");
        if (catBtn || statBtn) {
            const cardRoot = (catBtn || statBtn).closest("[data-health-card-root]");
            if (!cardRoot) return;

            if (catBtn) {
                cardRoot.querySelectorAll("[data-filter-category]").forEach((b) => b.classList.remove("active"));
                catBtn.classList.add("active");
            }
            if (statBtn) {
                cardRoot.querySelectorAll("[data-filter-status]").forEach((b) => b.classList.remove("active"));
                statBtn.classList.add("active");
            }

            const activeCat = cardRoot.querySelector("[data-filter-category].active")?.getAttribute("data-filter-category") || "all";
            const activeStat = cardRoot.querySelector("[data-filter-status].active")?.getAttribute("data-filter-status") || "all";

            let visibleCount = 0;
            cardRoot.querySelectorAll("[data-health-record-item]").forEach((item) => {
                const itemCat = item.getAttribute("data-category") || "other";
                const itemStat = item.getAttribute("data-status") || "upcoming";
                const isEditing = item.classList.contains("vax-record-editing");
                const matchesCat = activeCat === "all" || itemCat === activeCat;
                const matchesStat = activeStat === "all" || itemStat === activeStat;
                const show = isEditing || (matchesCat && matchesStat);
                item.classList.toggle("hidden", !show);
                if (show) visibleCount++;
            });

            const emptyMsg = cardRoot.querySelector("[data-health-filter-empty]");
            if (emptyMsg) {
                emptyMsg.classList.toggle("hidden", visibleCount > 0);
            }

            // Keep the Save PDF button synced with the active filter
            const pdfLink = cardRoot.querySelector("[data-pdf-export-link]");
            if (pdfLink) {
                const baseUrl = pdfLink.getAttribute("data-base-url") || "/Passport/PrintHealthRecord";
                const sep = baseUrl.includes("?") ? "&" : "?";
                pdfLink.setAttribute("href", `${baseUrl}${sep}category=${encodeURIComponent(activeCat)}&status=${encodeURIComponent(activeStat)}`);
            }
        }
    });

    document.addEventListener("change", (e) => {
        const fileInput = e.target.closest("[data-auto-submit-input]");
        if (fileInput && fileInput.files && fileInput.files.length > 0) {
            const form = fileInput.closest("form");
            if (form) form.submit();
            return;
        }

        const intervalSelect = e.target.closest("[data-booster-interval]");
        if (intervalSelect) {
            const form = intervalSelect.closest("[data-booster-form]");
            const dateInput = form ? form.querySelector("[data-booster-date]") : null;
            const baseIso = form ? form.getAttribute("data-base-date") : null;
            const code = intervalSelect.value;
            if (!dateInput || !baseIso || code === "custom") return;

            const parts = baseIso.split("-").map(Number);
            if (parts.length !== 3) return;
            const d = new Date(parts[0], parts[1] - 1, parts[2]);

            switch (code) {
                case "2w": d.setDate(d.getDate() + 14); break;
                case "3w": d.setDate(d.getDate() + 21); break;
                case "4w": d.setDate(d.getDate() + 28); break;
                case "1m": d.setMonth(d.getMonth() + 1); break;
                case "3m": d.setMonth(d.getMonth() + 3); break;
                case "6m": d.setMonth(d.getMonth() + 6); break;
                case "1y": d.setFullYear(d.getFullYear() + 1); break;
                default: return;
            }

            const yyyy = d.getFullYear();
            const mm = String(d.getMonth() + 1).padStart(2, "0");
            const dd = String(d.getDate()).padStart(2, "0");
            dateInput.value = `${yyyy}-${mm}-${dd}`;
        }
    });

    document.addEventListener("input", (e) => {
        const dateInput = e.target.closest("[data-booster-date]");
        if (dateInput) {
            const form = dateInput.closest("[data-booster-form]");
            const intervalSelect = form ? form.querySelector("[data-booster-interval]") : null;
            if (intervalSelect) intervalSelect.value = "custom";
        }
    });

    // ------------------------------------------------------------------------
    // 11. Playdate Matcher — Swipeable Discovery Card Deck (Drag + Buttons)
    // ------------------------------------------------------------------------
    const deckStage = document.getElementById("playdate-deck-stage");
    const cardStack = document.getElementById("playdate-card-stack");
    const passBtn = document.getElementById("playdate-pass-btn");
    const likeBtn = document.getElementById("playdate-like-btn");
    const swipeControls = document.getElementById("playdate-swipe-controls");
    const deckDoneCard = document.getElementById("playdate-deck-done");
    const matchBanner = document.getElementById("playdate-match-banner");
    const matchTitle = document.getElementById("playdate-match-title");
    const matchDetail = document.getElementById("playdate-match-detail");
    const matchesCountEl = document.getElementById("playdate-matches-count");

    if (deckStage && cardStack) {
        const fromPetId = deckStage.getAttribute("data-from-pet-id") || "";
        const petIndex = deckStage.getAttribute("data-pet-index") || "0";
        const tokenInput = document.querySelector('#playdate-antiforgery-form input[name="__RequestVerificationToken"]');
        let swipeBusy = false;

        function getTopCard() {
            const cards = cardStack.querySelectorAll("[data-swipe-card]");
            return cards.length > 0 ? cards[cards.length - 1] : null;
        }

        function checkEmptyDeck() {
            if (!getTopCard()) {
                cardStack.classList.add("hidden");
                if (swipeControls) swipeControls.classList.add("hidden");
                if (deckDoneCard) deckDoneCard.classList.remove("hidden");
            }
        }

        async function commitSwipe(card, isLike) {
            if (!card || swipeBusy) return;
            swipeBusy = true;

            const toPetId = card.getAttribute("data-to-pet-id") || "";
            card.style.transition = "transform 0.28s ease, opacity 0.28s ease";
            card.style.transform = `translate(${isLike ? 420 : -420}px, 24px) rotate(${isLike ? 18 : -18}deg)`;
            card.style.opacity = "0";

            try {
                const fd = new FormData();
                if (tokenInput) fd.append("__RequestVerificationToken", tokenInput.value);
                fd.append("fromPetId", fromPetId);
                fd.append("toPetId", toPetId);
                fd.append("isLike", isLike ? "true" : "false");
                fd.append("petIndex", petIndex);

                const resp = await fetch("/Playdate/Swipe", {
                    method: "POST",
                    headers: { "X-Requested-With": "XMLHttpRequest" },
                    body: fd
                });

                if (resp.ok) {
                    const data = await resp.json();
                    if (data && data.isMutualMatch && matchBanner && matchTitle && matchDetail) {
                        matchTitle.textContent = `It’s a Playdate Match with ${data.matchedPetName}!`;
                        matchDetail.textContent = `Connected with @${data.matchedOwnerUsername} in ${data.matchedArea || "your area"} — plan a park meetup!`;
                        matchBanner.classList.remove("hidden");
                        if (matchesCountEl) {
                            const cur = parseInt(matchesCountEl.textContent || "0", 10) || 0;
                            matchesCountEl.textContent = String(cur + 1);
                        }
                    }
                }
            } catch {
                // Keep UI smooth even if offline
            }

            setTimeout(() => {
                card.remove();
                swipeBusy = false;
                checkEmptyDeck();
                bindTopCardDrag();
            }, 260);
        }

        function bindTopCardDrag() {
            const card = getTopCard();
            if (!card || card.dataset.dragBound) return;
            card.dataset.dragBound = "1";

            let dragging = false;
            let startX = 0;
            let dx = 0;
            const likeStamp = card.querySelector(".stamp-like");
            const passStamp = card.querySelector(".stamp-pass");

            card.addEventListener("pointerdown", (e) => {
                if (swipeBusy) return;
                dragging = true;
                startX = e.clientX;
                dx = 0;
                card.style.transition = "none";
                card.setPointerCapture(e.pointerId);
            });

            card.addEventListener("pointermove", (e) => {
                if (!dragging) return;
                dx = e.clientX - startX;
                const rot = Math.max(-18, Math.min(18, dx / 18));
                card.style.transform = `translateX(${dx}px) rotate(${rot}deg)`;
                const ratio = Math.min(1, Math.abs(dx) / 90);
                if (likeStamp) likeStamp.style.opacity = dx > 12 ? String(ratio) : "0";
                if (passStamp) passStamp.style.opacity = dx < -12 ? String(ratio) : "0";
            });

            const finishDrag = () => {
                if (!dragging) return;
                dragging = false;
                if (dx > 95) {
                    commitSwipe(card, true);
                } else if (dx < -95) {
                    commitSwipe(card, false);
                } else {
                    card.style.transition = "transform 0.2s ease";
                    card.style.transform = "";
                    if (likeStamp) likeStamp.style.opacity = "0";
                    if (passStamp) passStamp.style.opacity = "0";
                }
            };

            card.addEventListener("pointerup", finishDrag);
            card.addEventListener("pointercancel", finishDrag);
        }

        if (passBtn) passBtn.addEventListener("click", () => commitSwipe(getTopCard(), false));
        if (likeBtn) likeBtn.addEventListener("click", () => commitSwipe(getTopCard(), true));
        bindTopCardDrag();
    }

    // ------------------------------------------------------------------------
    // 12. The Furparent Forum (Tambayan) — Composer Toggle & Live AJAX Voting
    // ------------------------------------------------------------------------
    const composerPanel = document.getElementById("forum-composer-panel");
    document.addEventListener("click", async (e) => {
        const compToggle = e.target.closest("[data-toggle-composer]");
        if (compToggle && composerPanel) {
            e.preventDefault();
            const willOpen = composerPanel.classList.contains("hidden");
            composerPanel.classList.toggle("hidden", !willOpen);
            return;
        }

        const voteBtn = e.target.closest("[data-vote-post]");
        if (voteBtn) {
            e.preventDefault();
            const postId = voteBtn.getAttribute("data-vote-post");
            const val = voteBtn.getAttribute("data-vote-val");
            const tokenInput = document.querySelector('#forum-antiforgery-form input[name="__RequestVerificationToken"]');
            if (!postId || !val) return;

            voteBtn.disabled = true;
            try {
                const fd = new FormData();
                if (tokenInput) fd.append("__RequestVerificationToken", tokenInput.value);
                fd.append("postId", postId);
                fd.append("value", val);

                const resp = await fetch("/Forum/Vote", {
                    method: "POST",
                    headers: { "X-Requested-With": "XMLHttpRequest" },
                    body: fd
                });

                if (resp.ok) {
                    const data = await resp.json();
                    const scoreEl = document.querySelector(`[data-vote-score="${postId}"]`);
                    const box = document.querySelector(`[data-vote-box="${postId}"]`);
                    if (scoreEl) scoreEl.textContent = String(data.score);
                    if (box) {
                        box.querySelector(".forum-vote-btn.up")?.classList.toggle("active", data.userVote === 1);
                        box.querySelector(".forum-vote-btn.down")?.classList.toggle("active", data.userVote === -1);
                    }
                }
            } finally {
                voteBtn.disabled = false;
            }
        }
    });
})();
