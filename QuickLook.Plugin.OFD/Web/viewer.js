
(() => {
    "use strict";

    let pages = [];
    let index = 0;
    let zoom = 1;
    let fitMode = true;

    // OFD 页面元素
    const viewport = document.getElementById("viewport");
    const host = document.getElementById("pageHost");
    const info = document.getElementById("pageInfo");

    // 签名状态元素
    const signatureStatusButton =
        document.getElementById("signatureStatusButton");

    const signatureStatusDot =
        document.getElementById("signatureStatusDot");

    const signatureStatusText =
        document.getElementById("signatureStatusText");

    // 新版详情面板
    const signatureDetailPanel =
        document.getElementById("signatureDetailPanel");

    const signatureDetailContent =
        document.getElementById("signatureDetailContent");

    const signatureDetailClose =
        document.getElementById("signatureDetailClose");

    // 兼容旧版详情面板
    const oldSignaturePanel =
        document.getElementById("signaturePanel");

    const oldSignatureSummary =
        document.getElementById("signatureSummary");

    const oldSignatureList =
        document.getElementById("signatureList");


    // ============================================================
    // OFD 页面显示
    // ============================================================

    function resizePage() {
        const img = document.getElementById("pageImage");

        if (!img || !img.naturalWidth || !viewport) {
            return;
        }

        const available = Math.max(
            100,
            viewport.clientWidth - 40
        );

        img.style.width = fitMode
            ? Math.round(
                Math.min(1, available / img.naturalWidth)
                * img.naturalWidth
            ) + "px"
            : Math.round(img.naturalWidth * zoom) + "px";

        img.style.height = "auto";
    }


    function showPage() {
        if (!pages.length || !host) {
            return;
        }

        host.innerHTML = "";

        const img = document.createElement("img");

        img.id = "pageImage";
        img.alt = "OFD 第 " + (index + 1) + " 页";
        img.src = pages[index];

        img.onload = resizePage;

        host.appendChild(img);

        if (info) {
            info.textContent =
                (index + 1) + " / " + pages.length;
        }

        const prev = document.getElementById("prev");
        const next = document.getElementById("next");

        if (prev) {
            prev.disabled = index === 0;
        }

        if (next) {
            next.disabled = index === pages.length - 1;
        }

        if (viewport) {
            viewport.scrollTop = 0;
            viewport.scrollLeft = 0;
        }
    }


    // ============================================================
    // 通用 DOM 辅助方法
    // ============================================================

    function addRow(parent, label, value) {
        if (
            value === null ||
            value === undefined ||
            value === ""
        ) {
            return;
        }

        const row = document.createElement("div");
        row.className = "signature-row";

        const labelElement = document.createElement("div");
        labelElement.className = "signature-label";
        labelElement.textContent = label;

        const valueElement = document.createElement("div");
        valueElement.className = "signature-value";
        valueElement.textContent = String(value);

        row.appendChild(labelElement);
        row.appendChild(valueElement);

        parent.appendChild(row);
    }


    function addSectionTitle(parent, title) {
        const element = document.createElement("h5");

        element.className = "signature-section-title";
        element.textContent = title;

        parent.appendChild(element);
    }


    function addDiagnostic(parent, diagnostics) {
        if (!diagnostics || !diagnostics.length) {
            return;
        }

        const details = document.createElement("details");
        details.className = "signature-diagnostics";

        const summary = document.createElement("summary");
        summary.textContent = "签名扫描诊断信息";

        const pre = document.createElement("pre");
        pre.style.whiteSpace = "pre-wrap";
        pre.style.wordBreak = "break-word";
        pre.style.fontSize = "12px";
        pre.textContent = diagnostics.join("\n");

        details.appendChild(summary);
        details.appendChild(pre);

        parent.appendChild(details);
    }



    function getSignatureStatus(data) {
        if (!data) {
            return {
                type: "unknown",
                text: "签名：未知"
            };
        }

        if (
            !data.signatureCount ||
            !data.signatures ||
            data.signatures.length === 0
        ) {
            return {
                type: "unknown",
                text: "签名：无签名"
            };
        }

        if (data.status === "Valid") {
            return {
                type: "valid",
                text: "签名：验证通过"
            };
        }

        if (data.status === "PartialValid") {
            return {
                type: "partial",
                text: "签名：部分验证通过"
            };
        }

        if (data.status === "Invalid") {
            return {
                type: "invalid",
                text: "签名：验证失败"
            };
        }

        return {
            type: "unknown",
            text: "签名：未完全验证"
        };
    }


    function updateSignatureToolbar(data) {
        if (
            !signatureStatusButton ||
            !signatureStatusDot ||
            !signatureStatusText
        ) {
            return;
        }

        const status = getSignatureStatus(data);

        signatureStatusText.textContent = status.text;

        // 清除所有旧状态
        signatureStatusDot.classList.remove(
            "valid",
            "partial",
            "invalid",
            "unknown"
        );

        signatureStatusButton.classList.remove(
            "valid",
            "partial",
            "invalid",
            "unknown"
        );

        // 添加当前状态
        signatureStatusDot.classList.add(status.type);
        signatureStatusButton.classList.add(status.type);

        signatureStatusButton.title =
            "点击查看数字签名详细信息";

        signatureStatusButton.disabled = false;
    }


    // ============================================================
    // 签名详情
    // ============================================================

    function getCertificate(sig) {
        return sig && sig.certificate
            ? sig.certificate
            : {};
    }


    function renderSignatureCard(sig, index) {
        const card = document.createElement("div");
        card.className = "signature-card";

        const title = document.createElement("h4");

        title.textContent =
            "签名 " + (index + 1) +
            " (" + (sig.signatureType || "未知类型") + ")";

        card.appendChild(title);

        const cert = getCertificate(sig);

        addSectionTitle(card, "签名验证");

        addRow(card, "签名 ID", sig.signatureId);
        addRow(card, "签名状态", sig.status);
        addRow(card, "验证说明", sig.message);

        addRow(
            card,
            "文件摘要验证",
            sig.referenceDigestsValid === true
                ? "通过"
                : sig.referenceDigestsValid === false
                    ? "失败"
                    : "未知"
        );

        addRow(
            card,
            "CMS 结构验证",
            sig.cmsStructureValid === true
                ? "通过"
                : sig.cmsStructureValid === false
                    ? "失败"
                    : "未知"
        );

        addRow(
            card,
            "CMS 签名值验证",
            sig.cmsSignatureValid === true
                ? "通过"
                : sig.cmsSignatureValid === false
                    ? "失败"
                    : "未知"
        );

        addSectionTitle(card, "签署者证书");

        addRow(
            card,
            "签署者",
            cert.subject || sig.signerSubject
        );

        addRow(
            card,
            "证书颁发者",
            cert.issuer || sig.signerIssuer
        );

        addRow(
            card,
            "证书序列号",
            cert.serialNumber
        );

        addRow(
            card,
            "证书版本",
            cert.version
        );

        addRow(
            card,
            "公钥算法",
            cert.publicKeyAlgorithm
        );

        addRow(
            card,
            "证书签名算法",
            cert.signatureAlgorithm
        );

        addSectionTitle(card, "签名算法");

        addRow(
            card,
            "签名算法",
            sig.signatureAlgorithm
        );

        addRow(
            card,
            "摘要算法",
            sig.digestAlgorithm
        );

        addSectionTitle(card, "证书有效期");

        addRow(
            card,
            "证书生效时间",
            cert.notBefore
        );

        addRow(
            card,
            "证书到期时间",
            cert.notAfter
        );

        addRow(
            card,
            "证书有效期状态",
            cert.status
        );

        addSectionTitle(card, "其他验证");

        addRow(
            card,
            "证书链验证",
            sig.certificateChainStatus || "尚未验证"
        );

        addRow(
            card,
            "证书吊销状态",
            sig.revocationStatus || "尚未验证"
        );

        addRow(
            card,
            "时间戳验证",
            sig.timestampStatus || "尚未验证"
        );

        if (
            sig.referenceErrors &&
            sig.referenceErrors.length
        ) {
            addRow(
                card,
                "摘要错误",
                sig.referenceErrors.join("；")
            );
        }

        if (
            sig.diagnostics &&
            sig.diagnostics.length
        ) {
            addRow(
                card,
                "签名诊断",
                sig.diagnostics.join("；")
            );
        }

        return card;
    }


    function renderSignatureDetails(data) {
        const panel = signatureDetailPanel || oldSignaturePanel;

        const content =
            signatureDetailContent || oldSignatureList;

        if (!panel || !content) {
            return;
        }

        content.innerHTML = "";

        // 汇总信息
        const summary = document.createElement("div");

        summary.className = "signature-summary";

        const signatureCount =
            data && data.signatureCount
                ? data.signatureCount
                : 0;

        const validCount =
            data && data.validSignatureCount
                ? data.validSignatureCount
                : 0;

        const status =
            data && data.status
                ? data.status
                : "Unknown";

        summary.textContent =
            "共 " + signatureCount + " 个签名，" +
            validCount + " 个完整验证通过，" +
            "总体状态：" + status;

        content.appendChild(summary);

        // 扫描诊断
        addDiagnostic(
            content,
            data ? data.scanDiagnostics : null
        );

        // 无签名
        if (
            !data ||
            !data.signatures ||
            data.signatures.length === 0
        ) {
            const empty = document.createElement("div");

            empty.className = "signature-empty";
            empty.textContent =
                "该 OFD 文件没有检测到数字签名。";

            content.appendChild(empty);
        } else {
            data.signatures.forEach(function (sig, i) {
                content.appendChild(
                    renderSignatureCard(sig, i)
                );
            });
        }

        // 兼容旧版 summary 元素
        if (oldSignatureSummary) {
            oldSignatureSummary.textContent =
                summary.textContent;
        }

        // 打开详情面板
        panel.style.display = "block";

        if (signatureDetailPanel) {
            signatureDetailPanel.classList.add("open");
        }
    }


    function closeSignatureDetails() {
        const panel = signatureDetailPanel || oldSignaturePanel;

        if (!panel) {
            return;
        }

        if (signatureDetailPanel) {
            signatureDetailPanel.classList.remove("open");
            signatureDetailPanel.style.display = "none";
        } else {
            panel.style.display = "none";
        }
    }


    // ============================================================
    // 对外接口：由 C# WebView2 调用
    //
    // renderSignatureInfo(summary)
    // ============================================================

    window.renderSignatureInfo = function (data) {
        if (!data) {
            data = {
                status: "Unknown",
                signatureCount: 0,
                validSignatureCount: 0,
                signatures: [],
                scanDiagnostics: []
            };
        }

        // 更新 Toolbar 状态
        updateSignatureToolbar(data);

        // 保存当前签名数据，供点击按钮时显示
        window.__ofdSignatureData = data;

        // 如果详情面板当前已打开，刷新内容
        const panel = signatureDetailPanel || oldSignaturePanel;

        if (
            panel &&
            (
                panel.classList.contains("open") ||
                panel.style.display === "block"
            )
        ) {
            renderSignatureDetails(data);
        }
    };


    // ============================================================
    // 事件绑定
    // ============================================================

    const prevButton = document.getElementById("prev");
    const nextButton = document.getElementById("next");

    const zoomInButton = document.getElementById("zoomIn");
    const zoomOutButton = document.getElementById("zoomOut");
    const fitButton = document.getElementById("fit");

    const printButton = document.getElementById("printBtn");


    if (prevButton) {
        prevButton.addEventListener("click", function () {
            if (index > 0) {
                index--;
                showPage();
            }
        });
    }


    if (nextButton) {
        nextButton.addEventListener("click", function () {
            if (index + 1 < pages.length) {
                index++;
                showPage();
            }
        });
    }


    if (zoomInButton) {
        zoomInButton.addEventListener("click", function () {
            fitMode = false;
            zoom = Math.min(zoom * 1.2, 5);
            resizePage();
        });
    }


    if (zoomOutButton) {
        zoomOutButton.addEventListener("click", function () {
            fitMode = false;
            zoom = Math.max(zoom / 1.2, 0.2);
            resizePage();
        });
    }


    if (fitButton) {
        fitButton.addEventListener("click", function () {
            fitMode = true;
            resizePage();
        });
    }


    if (printButton) {
        printButton.addEventListener("click", function () {
            console.log("[OFD] Print button clicked");
            window.print();
        });
    }


    // 点击 Toolbar 签名状态，打开详情
    if (signatureStatusButton) {
        signatureStatusButton.addEventListener(
            "click",
            function () {
                renderSignatureDetails(
                    window.__ofdSignatureData
                );
            }
        );
    }


    // 关闭详情
    if (signatureDetailClose) {
        signatureDetailClose.addEventListener(
            "click",
            closeSignatureDetails
        );
    }


    // 兼容旧版关闭按钮
    const oldCloseButton =
        document.getElementById("signatureClose");

    if (oldCloseButton) {
        oldCloseButton.addEventListener(
            "click",
            closeSignatureDetails
        );
    }


    window.addEventListener("resize", resizePage);


    // ============================================================
    // 加载 OFD 页面清单
    // ============================================================

    fetch("manifest.json")
        .then(function (response) {
            if (!response.ok) {
                throw new Error(
                    "读取页面清单失败：" + response.status
                );
            }

            return response.json();
        })
        .then(function (manifest) {
            pages = (manifest.pages || []).map(function (path) {
                return path;
            });

            if (!pages.length) {
                throw new Error(
                    "OFD 中没有可显示的页面"
                );
            }

            showPage();
        })
        .catch(function (error) {
            if (info) {
                info.textContent = "加载失败";
            }

            if (host) {
                host.innerHTML = "";

                const errorElement =
                    document.createElement("div");

                errorElement.id = "error";
                errorElement.textContent = error.message;

                host.appendChild(errorElement);
            }
        });


    // ============================================================
    // 初始签名状态
    // ============================================================

    updateSignatureToolbar(null);

})();
