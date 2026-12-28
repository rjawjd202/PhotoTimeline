"use strict";

const map = L.map("map", { worldCopyJump: true, preferCanvas: true }).setView([25, 0], 2);
const tiles = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
    maxZoom: 19,
    attribution: '© <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener">OpenStreetMap contributors</a>'
}).addTo(map);

const tileError = document.getElementById("tile-error");
let failedTiles = false;
tiles.on("loading", () => { failedTiles = false; });
tiles.on("tileerror", () => { failedTiles = true; tileError.hidden = false; });
tiles.on("load", () => { tileError.hidden = !failedTiles; });

const photoLayer = L.featureGroup().addTo(map);
const markers = new Map();
let mapRevision = 0;
let showingAll = false;

window.showPhotos = (photos, revision) => {
    mapRevision = revision;
    map.invalidateSize();
    photoLayer.clearLayers();
    markers.clear();

    const route = photos.filter(photo => photo.dated).map(photo => [photo.lat, photo.lng]);
    if (route.length > 1)
        L.polyline(route, { color: "#b6412e", weight: 3, dashArray: "7 5" }).addTo(photoLayer);

    for (const photo of photos) {
        let content;
        const marker = L.circleMarker([photo.lat, photo.lng], {
            radius: 7, color: "#fffdf8", weight: 2, fillColor: "#b6412e", fillOpacity: 1
        }).bindPopup(() => {
            if (content)
                return content;

            const popup = document.createElement("div");
            const preview = document.createElement("div");
            preview.className = "photo-preview";
            preview.textContent = "미리보기 불러오는 중…";
            const name = document.createElement("strong");
            name.textContent = photo.name;
            const time = document.createElement("div");
            time.textContent = photo.time;
            popup.append(preview, name, time);
            content = popup;
            return content;
        }).addTo(photoLayer);
        marker.on("popupopen", () => window.chrome.webview.postMessage({ revision, id: photo.id }));
        marker.on("popupclose", () => {
            content?.replaceChildren();
            content = undefined;
        });
        markers.set(photo.id, marker);
    }

    showingAll = true;
    fitAll();
};

function fitAll() {
    const bounds = photoLayer.getBounds();
    if (bounds.isValid())
        map.fitBounds(bounds, { padding: [28, 28], maxZoom: 15, animate: false });
}

// 처음에는 창 크기가 정해지기 전에 불릴 수 있어, 지도를 움직이기 전까지는 크기가 바뀌면 다시 맞춘다
map.on("resize", () => {
    if (showingAll)
        fitAll();
});
for (const type of ["pointerdown", "wheel", "keydown"])
    map.getContainer().addEventListener(type, () => { showingAll = false; }, { capture: true, passive: true });

window.showPreview = (revision, id, dataUrl) => {
    if (revision !== mapRevision)
        return;

    const marker = markers.get(id);
    if (!marker?.isPopupOpen())
        return;

    const popup = marker.getPopup();
    const preview = popup.getElement().querySelector(".photo-preview");
    if (!dataUrl) {
        preview.textContent = "미리보기를 열 수 없습니다.";
        popup.update();
        return;
    }

    const image = document.createElement("img");
    image.alt = "사진 미리보기";
    image.onload = () => {
        if (image.isConnected)
            popup.update();
    };
    image.src = dataUrl;
    preview.replaceChildren(image);
};

window.focusPhoto = (id, zoomIn) => {
    const marker = markers.get(id);
    if (!marker)
        return;

    showingAll = false;
    // 이동 애니메이션 중에 팝업을 열면 Leaflet 이 이동을 멈춰 팝업이 화면 밖에 걸린다
    map.setView(marker.getLatLng(), zoomIn ? Math.max(map.getZoom(), 15) : map.getZoom(), { animate: false });
    marker.openPopup();
};
