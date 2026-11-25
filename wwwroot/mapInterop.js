window.petKoYanMap = (function () {
    const CAMPUS_CENTER = { lat: 14.5979, lng: 121.0106 };
    const TYPE_COLORS = {
        Clinic: "teal",
        Park: "sage",
        Cafe: "coral",
        Others: "yellow"
    };

    let mapInstance = null;
    let markersLayer = null;
    let mapElement = null;
    let dotNetRef = null;
    let isPinning = false;
    let clickHandler = null;

    function ensureMap(elementId, dotNetHelper) {
        dotNetRef = dotNetHelper;
        const container = document.getElementById(elementId);
        if (!container || typeof L === "undefined") return;

        if (mapInstance && mapElement === container) {
            setTimeout(() => mapInstance && mapInstance.invalidateSize(), 50);
            return;
        }

        if (mapInstance) {
            try { mapInstance.remove(); } catch { }
            mapInstance = null;
            markersLayer = null;
        }

        mapElement = container;
        const map = L.map(container, {
            center: [CAMPUS_CENTER.lat, CAMPUS_CENTER.lng],
            zoom: 14,
            zoomControl: true
        });

        const osmLayer = L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
            attribution: "&copy; OpenStreetMap contributors &copy; CARTO",
            maxZoom: 20,
            subdomains: "abcd"
        }).addTo(map);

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

        clickHandler = function (e) {
            if (isPinning && dotNetRef) {
                dotNetRef.invokeMethodAsync("OnMapClicked", e.latlng.lat, e.latlng.lng);
            }
        };
        map.on("click", clickHandler);
    }

    function updateMap(elementId, venues, isAdmin, pinningActive, expanded, dotNetHelper) {
        ensureMap(elementId, dotNetHelper);
        isPinning = !!pinningActive;

        if (!mapInstance || !markersLayer) return;

        markersLayer.clearLayers();
        (venues || []).forEach(v => {
            if (!v.pin || typeof v.pin.lat !== "number" || typeof v.pin.lng !== "number") return;
            const color = TYPE_COLORS[v.type] || "teal";
            const marker = L.marker([v.pin.lat, v.pin.lng], {
                icon: L.divIcon({
                    className: "",
                    html: `<span class="leaflet-place-marker ${color}"><span></span></span>`,
                    iconSize: [36, 36],
                    iconAnchor: [18, 32]
                })
            }).bindTooltip(v.name || "Place").addTo(markersLayer);

            if (!isAdmin) {
                marker.on("click", () => {
                    if (dotNetRef) {
                        dotNetRef.invokeMethodAsync("OnVenueMarkerClicked", v.id);
                    }
                });
            }
        });

        setTimeout(() => {
            if (mapInstance) mapInstance.invalidateSize();
        }, 60);
    }

    function destroyMap() {
        if (mapInstance) {
            try { mapInstance.remove(); } catch { }
            mapInstance = null;
            markersLayer = null;
            mapElement = null;
        }
    }

    function scrollToElement(elementId) {
        setTimeout(() => {
            const el = document.getElementById(elementId);
            if (el) el.scrollIntoView({ behavior: "smooth", block: "start" });
        }, 50);
    }

    function focusElement(elementId) {
        setTimeout(() => {
            const el = document.getElementById(elementId);
            if (el) el.focus();
        }, 50);
    }

    function setLocalStorageItems(items) {
        if (!items) return;
        for (const key of Object.keys(items)) {
            try {
                localStorage.setItem(key, items[key]);
            } catch { }
        }
    }

    return {
        updateMap,
        destroyMap,
        scrollToElement,
        focusElement,
        setLocalStorageItems
    };
})();
