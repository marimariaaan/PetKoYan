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

    if (searchBox && searchInput && searchResults) {
        let debounceTimer = null;

        function hideResults() {
            searchResults.classList.add("hidden");
            searchResults.innerHTML = "";
        }

        function escapeHtml(text) {
            const div = document.createElement("div");
            div.textContent = text || "";
            return div.innerHTML;
        }

        function renderResults(items) {
            if (!items || items.length === 0) {
                searchResults.innerHTML = "<p>No matching pets, supplies, or places found.</p>";
                searchResults.classList.remove("hidden");
                return;
            }

            searchResults.innerHTML = items.map((item) => {
                const iconClass = item.category === "Supply List" ? "supplies" : "passport";
                return `
                    <a class="mvc-search-result-link" href="${escapeHtml(item.targetUrl)}">
                        <span class="search-result-icon ${iconClass}" aria-hidden="true">★</span>
                        <span>
                            <strong>${escapeHtml(item.title)}</strong>
                            <small>${escapeHtml(item.detail)}</small>
                        </span>
                        <em>${escapeHtml(item.category)}</em>
                    </a>
                `;
            }).join("");

            searchResults.classList.remove("hidden");
        }

        searchInput.addEventListener("input", () => {
            window.clearTimeout(debounceTimer);
            const q = searchInput.value.trim();
            if (!q) {
                hideResults();
                return;
            }

            debounceTimer = window.setTimeout(async () => {
                try {
                    const res = await fetch(`/Search/Query?q=${encodeURIComponent(q)}`, {
                        headers: { "Accept": "application/json" }
                    });
                    if (!res.ok) return;
                    const data = await res.json();
                    renderResults(data);
                } catch {
                    // Ignore transient network errors
                }
            }, 220);
        });

        if (searchClear) {
            searchClear.addEventListener("click", () => {
                searchInput.value = "";
                hideResults();
                searchInput.focus();
            });
        }

        document.addEventListener("click", (e) => {
            if (!searchBox.contains(e.target)) {
                hideResults();
            }
        });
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
})();
