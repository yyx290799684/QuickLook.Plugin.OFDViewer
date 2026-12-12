(() => {
    "use strict";
    let pages = [];
    let index = 0;
    let zoom = 1;
    let fitMode = true;
    const viewport = document.getElementById("viewport");
    const host = document.getElementById("pageHost");
    const info = document.getElementById("pageInfo");

    function resizePage() {
        const img = document.getElementById("pageImage");
        if (!img || !img.naturalWidth) return;
        const available = Math.max(100, viewport.clientWidth - 40);
        img.style.width = fitMode
            ? Math.round(Math.min(1, available / img.naturalWidth) * img.naturalWidth) + "px"
            : Math.round(img.naturalWidth * zoom) + "px";
        img.style.height = "auto";
    }

    function showPage() {
        if (!pages.length) return;
        host.innerHTML = "";
        const img = document.createElement("img");
        img.id = "pageImage";
        img.alt = "OFD 第 " + (index + 1) + " 页";
        img.src = pages[index];
        img.onload = resizePage;
        host.appendChild(img);
        info.textContent = (index + 1) + " / " + pages.length;
        document.getElementById("prev").disabled = index === 0;
        document.getElementById("next").disabled = index === pages.length - 1;
        viewport.scrollTop = 0;
        viewport.scrollLeft = 0;
    }

    document.getElementById("prev").addEventListener("click", () => {
        if (index > 0) { index--; showPage(); }
    });
    document.getElementById("next").addEventListener("click", () => {
        if (index + 1 < pages.length) { index++; showPage(); }
    });
    document.getElementById("zoomIn").addEventListener("click", () => {
        fitMode = false; zoom = Math.min(zoom * 1.2, 5); resizePage();
    });
    document.getElementById("zoomOut").addEventListener("click", () => {
        fitMode = false; zoom = Math.max(zoom / 1.2, 0.2); resizePage();
    });
    document.getElementById("fit").addEventListener("click", () => {
        fitMode = true; resizePage();
    });
    document.getElementById("printBtn").addEventListener("click", function () {
        console.log("[OFD] Print button clicked");

        window.print();
    });
    window.addEventListener("resize", resizePage);

    fetch("manifest.json")
        .then(response => {
            if (!response.ok) throw new Error("读取页面清单失败：" + response.status);
            return response.json();
        })
        .then(manifest => {
            pages = (manifest.pages || []).map(path => path);
            if (!pages.length) throw new Error("OFD 中没有可显示的页面");
            showPage();
        })
        .catch(error => {
            info.textContent = "加载失败";
            host.innerHTML = '<div id="error"></div>';
            document.getElementById("error").textContent = error.message;
        });
})();
