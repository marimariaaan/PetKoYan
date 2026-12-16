/**
 * ============================================================================
 * PetKo'Yan! — Interactive Directory & Leaflet Map (wwwroot/js/directory-map.js)
 * ============================================================================
 * Powers the /Directory page for both Pet Parents and Admins:
 *   - Initializes Leaflet centered on PUP Mabini Campus with a 2 km radius ring
 *   - Renders color-coded markers for every PlaceVenue loaded from SQLite
 *   - Supports Full-View map toggle (and Escape key to close)
 *   - User Mode: opens the Place Detail + Star Reviews modal on card/marker click
 *   - Admin Mode: Add/Edit Place modal with live Nominatim address geocoding
 *     (GET /Directory/Geocode) and Click-to-Pin on the map (POST /Directory/UpdatePin)
 * ============================================================================
 */

(function () {
    "use strict";

    const root = document.getElementById("directory-root");
    const dataScript = document.getElementById("directory-places-data");
    if (!root || !dataScript) return;

    const CAMPUS_CENTER = { lat: 14.5979, lng: 121.0106 };
    const TYPE_COLORS = {
        Clinic: "teal",
        Park: "sage",
        Cafe: "coral",
        Others: "yellow"
    };

    const isAdmin = root.getAttribute("data-is-admin") === "true";
    const initialSelectedId = parseInt(root.getAttribute("data-selected-place-id") || "", 10) || null;
    let pinningPlaceId = parseInt(root.getAttribute("data-pinning-place-id") || "", 10) || null;

    let places = [];
    try {
        places = JSON.parse(dataScript.textContent || "[]");
    } catch {
        places = [];
    }

    const mapCard = document.getElementById("campus-map");
    const mapBackdrop = document.getElementById("map-expanded-backdrop");
    const pinInstruction = document.getElementById("map-pin-instruction");
    const viewControl = document.getElementById("map-view-control");
    const toggleExpandBtn = document.getElementById("toggle-map-expand-btn");
    const toggleExpandLabel = document.getElementById("toggle-map-expand-label");
    const cancelPinBtn = document.getElementById("cancel-pin-btn");

    let mapInstance = null;
    let markersLayer = null;
    let mapExpanded = false;

    function escapeHtml(text) {
        const div = document.createElement("div");
        div.textContent = text || "";
        return div.innerHTML;
    }

    function getAntiForgeryToken() {
        const input = document.querySelector("#directory-antiforgery-form input[name='__RequestVerificationToken']");
        return input ? input.value : "";
    }

    // ------------------------------------------------------------------------
    // 1. Initialize Leaflet Map
    // ------------------------------------------------------------------------
    function initMap() {
        const container = document.getElementById("petkoyan-leaflet-map");
        if (!container || typeof L === "undefined") return;

        const map = L.map(container, {
            center: [CAMPUS_CENTER.lat, CAMPUS_CENTER.lng],
            zoom: 14,
            zoomControl: true
        });

        const osmLayer = L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
            attribution: "&copy; OpenStreetMap contributors",
            maxZoom: 20,
            subdomains: "abcd"
        }).addTo(map);

        // Fallback tile layer if OpenStreetMap fails to load
        let fallbackUsed = false;
        osmLayer.on("tileerror", () => {
            if (!fallbackUsed) {
                fallbackUsed = true;
                map.removeLayer(osmLayer);
                L.tileLayer("https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}", {
                    attribution: "Tiles &copy; Esri",
                    maxZoom: 19
                }).addTo(map);
            }
        });

        // 2 km radius ring around PUP Mabini Campus
        L.circle([CAMPUS_CENTER.lat, CAMPUS_CENTER.lng], {
            radius: 2000,
            color: "#B05A32",
            weight: 4,
            dashArray: "12 12",
            fillColor: "#FAE185",
            fillOpacity: 0.08
        }).addTo(map);

        L.marker([CAMPUS_CENTER.lat + 0.0127, CAMPUS_CENTER.lng + 0.0131], {
            interactive: false,
            icon: L.divIcon({
                className: "",
                html: '<span class="radius-map-label">2 km radius</span>',
                iconSize: [88, 28],
                iconAnchor: [0, 14]
            })
        }).addTo(map);

        L.marker([CAMPUS_CENTER.lat, CAMPUS_CENTER.lng], {
            icon: L.divIcon({
                className: "",
                html: '<span class="leaflet-campus-marker"><span></span></span>',
                iconSize: [46, 46],
                iconAnchor: [23, 42]
            })
        }).bindTooltip("PUP Mabini Campus").addTo(map);

        markersLayer = L.layerGroup().addTo(map);
        mapInstance = map;

        // The side map changes size with the page layout (e.g. when card photos load)
        if (window.ResizeObserver) {
            new ResizeObserver(() => map.invalidateSize()).observe(container);
        }

        // Admin Click-to-Pin handler
        map.on("click", async (e) => {
            if (!isAdmin || !pinningPlaceId) return;

            const placeId = pinningPlaceId;
            const { lat, lng } = e.latlng;

            try {
                const res = await fetch("/Directory/UpdatePin", {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": getAntiForgeryToken()
                    },
                    body: JSON.stringify({ placeId, lat, lng })
                });

                if (res.ok) {
                    const target = places.find((p) => p.id === placeId);
                    if (target) {
                        target.lat = lat;
                        target.lng = lng;
                    }
                    setPinningMode(null);
                    renderMarkers();
                    flyToPin(lat, lng);
                }
            } catch {
                // Keep pinning active if request fails
            }
        });

        renderMarkers();
    }

    function renderMarkers() {
        if (!mapInstance || !markersLayer) return;
        markersLayer.clearLayers();

        places.forEach((v) => {
            if (typeof v.lat !== "number" || typeof v.lng !== "number") return;
            const color = TYPE_COLORS[v.type] || "teal";
            const marker = L.marker([v.lat, v.lng], {
                icon: L.divIcon({
                    className: "",
                    html: `<span class="leaflet-place-marker ${color}"><span></span></span>`,
                    iconSize: [36, 36],
                    iconAnchor: [18, 32]
                })
            }).bindTooltip(escapeHtml(v.name || "Place")).addTo(markersLayer);

            if (!isAdmin) {
                marker.on("click", () => openPlaceDetail(v.id));
            }
        });

        window.setTimeout(() => mapInstance && mapInstance.invalidateSize(), 60);
    }

    function flyToPin(lat, lng) {
        if (mapInstance && typeof lat === "number" && typeof lng === "number") {
            // Re-measure first so the pin lands in the middle of the narrow side map too
            mapInstance.invalidateSize({ animate: false });
            mapInstance.flyTo([lat, lng], 16, { duration: 0.6 });
        }
    }

    // ------------------------------------------------------------------------
    // 2. Full-View Expand Toggle & Pinning State
    // ------------------------------------------------------------------------
    function setMapExpanded(expanded) {
        mapExpanded = expanded;
        if (mapCard) mapCard.classList.toggle("expanded", expanded);
        if (mapBackdrop) mapBackdrop.classList.toggle("hidden", !expanded);
        if (toggleExpandLabel) toggleExpandLabel.textContent = expanded ? "Close view" : "Full view";
        window.setTimeout(() => mapInstance && mapInstance.invalidateSize(), 80);
    }

    function setPinningMode(placeId) {
        pinningPlaceId = placeId;
        const active = !!placeId;
        if (mapCard) mapCard.classList.toggle("pinning", active);
        if (pinInstruction) pinInstruction.classList.toggle("hidden", !active);
        if (viewControl) viewControl.classList.toggle("hidden", active);
        if (active && mapCard) {
            mapCard.scrollIntoView({ behavior: "smooth", block: "center" });
        }
    }

    if (toggleExpandBtn) {
        toggleExpandBtn.addEventListener("click", () => setMapExpanded(!mapExpanded));
    }
    if (mapBackdrop) {
        mapBackdrop.addEventListener("click", () => setMapExpanded(false));
    }
    if (cancelPinBtn) {
        cancelPinBtn.addEventListener("click", () => setPinningMode(null));
    }

    // ------------------------------------------------------------------------
    // 3. User Mode: Place Detail + 1–5 Star Reviews Modal
    // ------------------------------------------------------------------------
    const detailModal = document.getElementById("place-detail-modal");
    const closeDetailBtn = document.getElementById("close-place-detail-btn");
    const detailType = document.getElementById("place-detail-type");
    const detailTitle = document.getElementById("place-detail-title");
    const detailInfo = document.getElementById("place-detail-info");
    const detailAddress = document.getElementById("place-detail-address");
    const detailReviews = document.getElementById("place-detail-reviews");
    const reviewPlaceIdInput = document.getElementById("review-place-id");
    const reviewRatingInput = document.getElementById("review-rating-input");
    const starPicker = document.getElementById("star-picker-buttons");

    function updateStarPicker(rating) {
        if (!reviewRatingInput || !starPicker) return;
        reviewRatingInput.value = String(rating);
        starPicker.querySelectorAll("button[data-star]").forEach((btn) => {
            const starVal = parseInt(btn.getAttribute("data-star") || "0", 10);
            btn.classList.toggle("selected", starVal <= rating);
        });
    }

    function setReviewFormMode(mode) {
        document.getElementById("review-form")?.classList.toggle("hidden", mode === "closed");
        document.getElementById("cancel-review-edit-btn")?.classList.toggle("hidden", mode !== "edit");
        const submitBtn = document.getElementById("review-submit-btn");
        if (submitBtn) submitBtn.textContent = mode === "edit" ? "Save changes" : "Post review";
    }

    detailReviews?.addEventListener("click", (e) => {
        if (!e.target.closest("[data-edit-review]")) return;
        const place = places.find((p) => String(p.id) === reviewPlaceIdInput.value);
        const own = place?.reviews.find((r) => r.mine);
        if (!own) return;

        updateStarPicker(own.rating);
        document.getElementById("review-comment-input").value = own.comment || "";
        setReviewFormMode("edit");
        document.getElementById("review-form").scrollIntoView({ behavior: "smooth", block: "nearest" });
    });

    document.getElementById("cancel-review-edit-btn")?.addEventListener("click", () => setReviewFormMode("closed"));

    function openPlaceDetail(placeId) {
        if (!detailModal) return;
        const place = places.find((p) => p.id === placeId);
        if (!place) return;

        if (detailType) detailType.textContent = place.type;
        if (detailTitle) detailTitle.textContent = place.name;
        if (detailInfo) detailInfo.textContent = place.info || "";
        if (detailAddress) detailAddress.textContent = place.address || "";
        if (reviewPlaceIdInput) reviewPlaceIdInput.value = String(place.id);
        updateStarPicker(0);
        document.getElementById("review-rating-error")?.classList.add("hidden");
        const commentInput = document.getElementById("review-comment-input");
        if (commentInput) commentInput.value = "";

        if (detailReviews) {
            if (place.reviews && place.reviews.length > 0) {
                detailReviews.innerHTML = place.reviews.map((rev) => {
                    const stars = "★".repeat(Math.max(0, Math.min(5, rev.rating))) +
                                  "☆".repeat(Math.max(0, 5 - Math.max(0, Math.min(5, rev.rating))));
                    return `
                        <article>
                            <strong>@${escapeHtml(rev.user)}</strong>
                            <span>${stars}</span>
                            ${rev.comment ? `<p>${escapeHtml(rev.comment)}</p>` : ""}
                            ${rev.mine ? '<button type="button" class="text-button review-edit-btn" data-edit-review>Edit</button>' : ""}
                        </article>
                    `;
                }).join("");
            } else {
                detailReviews.innerHTML = '<p class="empty-reviews">Be the first pet parent to review this place.</p>';
            }
        }

        // Users who already rated only see the form after pressing Edit
        setReviewFormMode(place.reviews.some((r) => r.mine) ? "closed" : "new");

        flyToPin(place.lat, place.lng);
        detailModal.classList.remove("hidden");
    }

    if (starPicker) {
        starPicker.addEventListener("click", (e) => {
            const btn = e.target.closest("button[data-star]");
            if (!btn) return;
            updateStarPicker(parseInt(btn.getAttribute("data-star") || "0", 10));
            document.getElementById("review-rating-error")?.classList.add("hidden");
        });
    }

    document.getElementById("review-form")?.addEventListener("submit", (e) => {
        if (Number(reviewRatingInput.value) >= 1) return;
        e.preventDefault();
        document.getElementById("review-rating-error")?.classList.remove("hidden");
    });

    if (closeDetailBtn && detailModal) {
        closeDetailBtn.addEventListener("click", () => detailModal.classList.add("hidden"));
        detailModal.addEventListener("click", (e) => {
            if (e.target === detailModal) detailModal.classList.add("hidden");
        });
    }

    if (!isAdmin) {
        document.querySelectorAll("[data-venue-card]").forEach((card) => {
            const id = parseInt(card.getAttribute("data-venue-card") || "", 10);
            card.addEventListener("click", () => openPlaceDetail(id));
            card.addEventListener("keydown", (e) => {
                if (e.key === "Enter" || e.key === " ") {
                    e.preventDefault();
                    openPlaceDetail(id);
                }
            });
        });
    }

    // ------------------------------------------------------------------------
    // 4. Admin Mode: Add / Edit Place Modal + Live Address Geocoding
    // ------------------------------------------------------------------------
    const editorModal = document.getElementById("place-editor-modal");
    const openAddBtn = document.getElementById("open-add-place-btn");
    const closeEditorBtn = document.getElementById("close-place-editor-btn");
    const editorTitle = document.getElementById("place-editor-title");
    const editorSubmitLabel = document.getElementById("editor-submit-label");
    const editorId = document.getElementById("editor-place-id");
    const editorName = document.getElementById("editor-place-name");
    const editorAddress = document.getElementById("editor-place-address");
    const editorType = document.getElementById("editor-place-type");
    const editorInfo = document.getElementById("editor-place-info");
    const editorPhotoUrl = document.getElementById("editor-place-photo-url");
    const editorLat = document.getElementById("editor-place-lat");
    const editorLng = document.getElementById("editor-place-lng");
    const editorColorNote = document.getElementById("editor-color-note");
    const editorGeocodeStatus = document.getElementById("editor-geocode-status");
    const editorPhotoInput = document.getElementById("editor-photo-input");
    const editorPhotoPreview = document.getElementById("editor-photo-preview");
    const editorPhotoPlaceholder = document.getElementById("editor-photo-placeholder");

    function updatePhotoPreview(url) {
        if (!editorPhotoPreview || !editorPhotoPlaceholder) return;
        if (url) {
            editorPhotoPreview.src = url;
            editorPhotoPreview.classList.remove("hidden");
            editorPhotoPlaceholder.classList.add("hidden");
        } else {
            editorPhotoPreview.src = "";
            editorPhotoPreview.classList.add("hidden");
            editorPhotoPlaceholder.classList.remove("hidden");
        }
    }

    function updateTypeColorNote() {
        if (!editorType || !editorColorNote) return;
        const color = TYPE_COLORS[editorType.value] || "teal";
        editorColorNote.textContent = `Card and pin color: ${color}`;
    }

    function openPlaceEditor(place) {
        if (!editorModal) return;
        const editing = !!place;

        if (editorTitle) editorTitle.textContent = editing ? "Edit this place" : "Add a new place";
        if (editorSubmitLabel) editorSubmitLabel.textContent = editing ? "Save place changes" : "Save & pin on map";
        if (editorId) editorId.value = editing ? String(place.id) : "";
        if (editorName) editorName.value = editing ? place.name : "";
        if (editorAddress) editorAddress.value = editing ? (place.address || "") : "";
        if (editorType) editorType.value = editing ? place.type : "Clinic";
        if (editorInfo) editorInfo.value = editing ? (place.info || "") : "";
        if (editorPhotoUrl) editorPhotoUrl.value = editing ? (place.photoUrl || "") : "";
        if (editorLat) editorLat.value = editing && place.lat != null ? String(place.lat) : "";
        if (editorLng) editorLng.value = editing && place.lng != null ? String(place.lng) : "";
        if (editorGeocodeStatus) editorGeocodeStatus.textContent = "";
        if (editorPhotoInput) editorPhotoInput.value = "";

        updatePhotoPreview(editing ? place.photoUrl : "");
        updateTypeColorNote();
        editorModal.classList.remove("hidden");
    }

    if (isAdmin) {
        if (openAddBtn) openAddBtn.addEventListener("click", () => openPlaceEditor(null));
        if (closeEditorBtn && editorModal) {
            closeEditorBtn.addEventListener("click", () => editorModal.classList.add("hidden"));
            editorModal.addEventListener("click", (e) => {
                if (e.target === editorModal) editorModal.classList.add("hidden");
            });
        }

        document.querySelectorAll("[data-venue-card]").forEach((card) => {
            card.addEventListener("click", (e) => {
                if (e.target.closest("button, form")) return;
                const id = parseInt(card.getAttribute("data-venue-card") || "", 10);
                const place = places.find((p) => p.id === id);
                if (place) flyToPin(place.lat, place.lng);
            });
        });

        document.querySelectorAll("[data-edit-place]").forEach((btn) => {
            btn.addEventListener("click", () => {
                const id = parseInt(btn.getAttribute("data-edit-place") || "", 10);
                const place = places.find((p) => p.id === id);
                if (place) openPlaceEditor(place);
            });
        });

        document.querySelectorAll("[data-start-pin]").forEach((btn) => {
            btn.addEventListener("click", () => {
                const id = parseInt(btn.getAttribute("data-start-pin") || "", 10);
                setPinningMode(id);
                const place = places.find((p) => p.id === id);
                if (place) flyToPin(place.lat, place.lng);
            });
        });

        if (editorType) {
            editorType.addEventListener("change", updateTypeColorNote);
        }

        if (editorPhotoInput) {
            editorPhotoInput.addEventListener("change", () => {
                const file = editorPhotoInput.files && editorPhotoInput.files[0];
                if (!file) return;
                const reader = new FileReader();
                reader.onload = () => updatePhotoPreview(reader.result);
                reader.readAsDataURL(file);
            });
        }

        // Debounced live address geocoding via GET /Directory/Geocode
        if (editorAddress && editorGeocodeStatus) {
            let geocodeTimer = null;

            async function runGeocode() {
                const addr = editorAddress.value.trim();
                if (addr.length < 4) {
                    editorGeocodeStatus.textContent = "";
                    return;
                }

                editorGeocodeStatus.textContent = "Looking up address...";
                try {
                    const res = await fetch(`/Directory/Geocode?address=${encodeURIComponent(addr)}`);
                    if (!res.ok) return;
                    const data = await res.json();
                    if (data.found) {
                        if (editorLat) editorLat.value = String(data.lat);
                        if (editorLng) editorLng.value = String(data.lng);
                        editorGeocodeStatus.textContent = `Pin found: ${data.displayName}`;
                        flyToPin(data.lat, data.lng);
                    } else {
                        editorGeocodeStatus.textContent = "Address not found. Try adding the barangay or city.";
                    }
                } catch {
                    editorGeocodeStatus.textContent = "Could not reach the map service. Check your internet.";
                }
            }

            editorAddress.addEventListener("input", () => {
                window.clearTimeout(geocodeTimer);
                geocodeTimer = window.setTimeout(runGeocode, 850);
            });
        }
    }

    // Escape closes modals, full-view map, or pinning mode
    document.addEventListener("keydown", (e) => {
        if (e.key !== "Escape") return;
        if (mapExpanded) setMapExpanded(false);
        if (pinningPlaceId) setPinningMode(null);
        if (detailModal) detailModal.classList.add("hidden");
        if (editorModal) editorModal.classList.add("hidden");
    });

    // Boot map & apply initial state from query parameters
    initMap();
    if (pinningPlaceId && isAdmin) {
        setPinningMode(pinningPlaceId);
    }
    if (initialSelectedId && !isAdmin) {
        openPlaceDetail(initialSelectedId);
    }
})();
