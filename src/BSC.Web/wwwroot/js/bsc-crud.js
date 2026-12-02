/* ==========================================================================
   BSC Enterprise DevExpress 26.1.3 CRUD Modal, Grid, Validation & API Helper
   ========================================================================== */
(function (window, $) {
    "use strict";

    if (!$ || !window.DevExpress) {
        return;
    }

    const dx = window.DevExpress;
    let sharedLoadPanel = null;
    let loadCounter = 0;

    function escapeHtml(value) {
        if (value === null || value === undefined) return "";
        return String(value)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#39;");
    }

    function getAntiForgeryToken() {
        const el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : "";
    }

    function ensureLoadPanel() {
        if (sharedLoadPanel) return sharedLoadPanel;
        let host = document.getElementById("bsc-global-loadpanel");
        if (!host) {
            host = document.createElement("div");
            host.id = "bsc-global-loadpanel";
            document.body.appendChild(host);
        }
        sharedLoadPanel = $(host).dxLoadPanel({
            shadingColor: "rgba(15, 23, 42, 0.28)",
            visible: false,
            showIndicator: true,
            showPane: true,
            shading: true,
            hideOnOutsideClick: false,
            message: "Processing..."
        }).dxLoadPanel("instance");
        return sharedLoadPanel;
    }

    function showLoading(message) {
        loadCounter++;
        const panel = ensureLoadPanel();
        panel.option("message", message || "Processing...");
        panel.option("visible", true);
    }

    function hideLoading() {
        loadCounter = Math.max(0, loadCounter - 1);
        if (loadCounter === 0 && sharedLoadPanel) {
            sharedLoadPanel.option("visible", false);
        }
    }

    function notify(message, type, displayTime) {
        dx.ui.notify({
            message: message || "",
            type: type || "info",
            displayTime: displayTime || 3600,
            position: { my: "top right", at: "top right", of: window, offset: "-20 20" },
            maxWidth: 460
        });
    }

    function notifySuccess(message) {
        notify(message || "Operation completed successfully.", "success", 3200);
    }

    function notifyError(message) {
        notify(message || "An error occurred while processing the request.", "error", 5200);
    }

    function parseErrorPayload(payload, statusCode) {
        if (!payload) {
            return {
                message: `Request failed (HTTP ${statusCode}).`,
                details: []
            };
        }
        if (typeof payload === "string") {
            return { message: payload, details: [] };
        }
        const details = [];
        if (Array.isArray(payload.details)) {
            payload.details.forEach(function (d) {
                if (d && d.errorMessage) {
                    const prefix = d.propertyName ? d.propertyName + ": " : "";
                    details.push(prefix + d.errorMessage);
                }
            });
        } else if (payload.errors && typeof payload.errors === "object") {
            Object.keys(payload.errors).forEach(function (k) {
                const list = payload.errors[k];
                if (Array.isArray(list)) {
                    list.forEach(function (msg) {
                        details.push((k ? k + ": " : "") + msg);
                    });
                }
            });
        }
        const mainMsg = payload.error || payload.message || payload.title || `Request failed (HTTP ${statusCode}).`;
        return { message: mainMsg, details: details };
    }

    async function request(url, options) {
        const opts = options || {};
        const method = (opts.method || "GET").toUpperCase();
        const headers = Object.assign({
            "X-Requested-With": "XMLHttpRequest",
            "X-Bsc-Ui-Trigger": "1",
            "X-Bsc-Ui-Route": window.location.pathname || "/"
        }, opts.headers || {});
        if (opts.uiAction) headers["X-Bsc-Ui-Action"] = String(opts.uiAction);
        if (opts.uiEntity) headers["X-Bsc-Ui-Entity"] = String(opts.uiEntity);
        let body = opts.body;

        if (method !== "GET" && method !== "HEAD") {
            const token = getAntiForgeryToken();
            if (token && !headers["RequestVerificationToken"]) {
                headers["RequestVerificationToken"] = token;
            }
            if (body !== undefined && body !== null && !(body instanceof FormData) && typeof body !== "string") {
                headers["Content-Type"] = "application/json; charset=utf-8";
                body = JSON.stringify(body);
            }
        }

        const useLoader = opts.showLoading !== false;
        if (useLoader) showLoading(opts.loadingMessage || (method === "GET" ? "Loading data..." : "Saving changes..."));

        try {
            const response = await fetch(url, {
                method: method,
                headers: headers,
                body: body,
                credentials: "same-origin"
            });

            const text = await response.text();
            let parsed = null;
            if (text) {
                try {
                    parsed = JSON.parse(text);
                } catch (_) {
                    parsed = text;
                }
            }

            if (response.status === 401 || (response.redirected && response.url && response.url.indexOf("/Account/Account/Login") !== -1)) {
                notifyError("Your session has expired. Redirecting to sign-in...");
                if (window.bscAuth && typeof window.bscAuth.redirectToLogin === "function") {
                    setTimeout(function () { window.bscAuth.redirectToLogin(true); }, 600);
                }
                return { ok: false, status: 401, error: "Session expired.", details: [] };
            }

            if (response.status === 403) {
                const msg403 = "Access denied: you do not have permission to perform this action.";
                if (opts.notifyOnError !== false) {
                    notifyError(msg403);
                }
                return { ok: false, status: 403, error: msg403, details: [], data: parsed };
            }

            if (!response.ok) {
                const err = parseErrorPayload(parsed, response.status);
                if (opts.notifyOnError !== false) {
                    notifyError(err.details.length ? err.details[0] : err.message);
                }
                return { ok: false, status: response.status, error: err.message, details: err.details, data: parsed };
            }

            if (parsed && parsed.ok === false) {
                const err = parseErrorPayload(parsed, response.status);
                if (opts.notifyOnError !== false) {
                    notifyError(err.details.length ? err.details[0] : err.message);
                }
                return { ok: false, status: response.status, error: err.message, details: err.details, data: parsed };
            }

            return { ok: true, status: response.status, data: parsed };
        } catch (ex) {
            const msg = ex && ex.message ? ex.message : "Network error while contacting server.";
            if (opts.notifyOnError !== false) {
                notifyError(msg);
            }
            return { ok: false, status: 0, error: msg, details: [] };
        } finally {
            if (useLoader) hideLoading();
        }
    }

    function confirmAction(opts) {
        const cfg = opts || {};
        const title = cfg.title || "Confirm Action";
        const messageText = cfg.messageText || "Are you sure you want to proceed?";
        const subText = cfg.subText || "";
        const safeHtml =
            '<div style="font-size:14px;color:#0f172a;line-height:1.5;">' +
            escapeHtml(messageText) +
            (subText
                ? '<div style="margin-top:8px;font-size:12px;color:#64748b;">' + escapeHtml(subText) + "</div>"
                : "") +
            "</div>";
        return dx.ui.dialog.confirm(safeHtml, title);
    }

    function createDataStore(options) {
        const key = options.key || "id";
        return new dx.data.CustomStore({
            key: key,
            load: async function () {
                const url = typeof options.listUrl === "function" ? options.listUrl() : options.listUrl;
                const res = await request(url, { method: "GET", showLoading: !!options.showLoadIndicator });
                if (!res.ok) {
                    throw new Error(res.error || "Failed to load records.");
                }
                if (Array.isArray(res.data)) return res.data;
                if (res.data && Array.isArray(res.data.items)) return res.data.items;
                if (res.data && Array.isArray(res.data.data)) return res.data.data;
                return [];
            }
        });
    }

    function buildTitleTemplate(title, subtitle) {
        return function (titleElement) {
            const wrap = $("<div>").addClass("bsc-modal-title-wrap");
            $("<div>").addClass("bsc-modal-title-main").text(title || "").appendTo(wrap);
            if (subtitle) {
                $("<div>").addClass("bsc-modal-title-sub").text(subtitle).appendTo(wrap);
            }
            wrap.appendTo(titleElement);
        };
    }

    function renderErrorBox($box, errorMsg, details) {
        $box.empty();
        if (!errorMsg && (!details || !details.length)) {
            $box.hide();
            return;
        }
        $("<strong>").text(errorMsg || "Validation Error").appendTo($box);
        if (details && details.length) {
            const $ul = $("<ul>");
            details.forEach(function (d) {
                $("<li>").text(d).appendTo($ul);
            });
            $ul.appendTo($box);
        }
        $box.show();
    }

    function openFormModal(options) {
        const cfg = options || {};
        const validationGroup = cfg.validationGroup || ("bscFormGroup_" + Date.now() + "_" + Math.floor(Math.random() * 1000));
        const host = document.createElement("div");
        document.body.appendChild(host);

        let formInstance = null;
        let popupInstance = null;
        let saveBtnInstance = null;
        let $errorBox = null;
        let isSubmitting = false;
        const formData = $.extend(true, {}, cfg.formData || {});

        async function handleSubmit() {
            if (cfg.readOnly) {
                popupInstance.hide();
                return;
            }
            if (isSubmitting) return;
            const validation = formInstance.validate();
            if (!validation.isValid) {
                renderErrorBox($errorBox, "Please correct the highlighted required fields before saving.", []);
                notifyError("Please complete all required fields.");
                return;
            }

            let payload = $.extend(true, {}, formInstance.option("formData"));
            if (typeof cfg.beforeSubmit === "function") {
                const transformed = cfg.beforeSubmit(payload, formInstance);
                if (transformed === false) return;
                if (transformed && typeof transformed === "object") {
                    payload = transformed;
                }
            }

            isSubmitting = true;
            $errorBox.hide().empty();
            if (saveBtnInstance) saveBtnInstance.option("disabled", true);

            try {
                const res = await request(cfg.saveUrl, {
                    method: cfg.method || "POST",
                    body: payload,
                    loadingMessage: cfg.loadingMessage || "Saving changes...",
                    notifyOnError: false
                });

                if (!res.ok) {
                    renderErrorBox($errorBox, res.error, res.details);
                    notifyError(res.details && res.details.length ? res.details[0] : res.error);
                    return;
                }

                notifySuccess(cfg.successMessage || (res.data && res.data.message) || "Saved successfully.");
                popupInstance.hide();
                if (typeof cfg.onSaved === "function") {
                    await cfg.onSaved(res.data, payload);
                }
            } finally {
                isSubmitting = false;
                if (saveBtnInstance) saveBtnInstance.option("disabled", false);
            }
        }

        const toolbarItems = [];
        if (!cfg.readOnly) {
            toolbarItems.push({
                widget: "dxButton",
                toolbar: "bottom",
                location: "after",
                options: {
                    text: cfg.cancelText || "Cancel",
                    stylingMode: "outlined",
                    onClick: function () {
                        popupInstance.hide();
                    }
                }
            });
            toolbarItems.push({
                widget: "dxButton",
                toolbar: "bottom",
                location: "after",
                options: {
                    text: cfg.submitText || "Save",
                    type: "default",
                    stylingMode: "contained",
                    validationGroup: validationGroup,
                    onInitialized: function (e) {
                        saveBtnInstance = e.component;
                    },
                    onClick: function () {
                        handleSubmit();
                    }
                }
            });
        } else {
            toolbarItems.push({
                widget: "dxButton",
                toolbar: "bottom",
                location: "after",
                options: {
                    text: "Close",
                    type: "default",
                    stylingMode: "contained",
                    onClick: function () {
                        popupInstance.hide();
                    }
                }
            });
        }

        popupInstance = $(host).dxPopup({
            visible: true,
            width: cfg.width || "min(820px, 95vw)",
            maxWidth: "96vw",
            height: "auto",
            maxHeight: "90vh",
            dragEnabled: true,
            resizeEnabled: true,
            hideOnOutsideClick: false,
            showTitle: true,
            showCloseButton: true,
            titleTemplate: buildTitleTemplate(cfg.title || "Record Details", cfg.subtitle || ""),
            toolbarItems: toolbarItems,
            contentTemplate: function (contentElement) {
                const $scrollContainer = $("<div>").appendTo(contentElement);
                $scrollContainer.dxScrollView({
                    width: "100%",
                    height: "100%",
                    showScrollbar: "onHover",
                    contentTemplate: function (scrollContent) {
                        const $body = $("<div>").addClass("bsc-popup-body").appendTo(scrollContent);
                        $errorBox = $("<div>").addClass("bsc-modal-error").attr("role", "alert").appendTo($body);
                        const $formHost = $("<div>").appendTo($body);
                        formInstance = $formHost.dxForm({
                            formData: formData,
                            readOnly: !!cfg.readOnly,
                            labelMode: "outside",
                            showRequiredMark: true,
                            showOptionalMark: false,
                            showColonAfterLabel: false,
                            colCount: cfg.colCount || "auto",
                            colCountByScreen: cfg.colCountByScreen || { xs: 1, sm: 2 },
                            validationGroup: validationGroup,
                            items: cfg.items || [],
                            onFieldDataChanged: cfg.onFieldDataChanged || null,
                            onEditorEnterKey: function () {
                                if (!cfg.readOnly) handleSubmit();
                            }
                        }).dxForm("instance");
                    }
                });
            },
            onShown: async function () {
                if (cfg.loadUrl && formInstance) {
                    const loaded = await request(cfg.loadUrl, {
                        method: "GET",
                        loadingMessage: "Loading record details...",
                        notifyOnError: false
                    });
                    if (!loaded.ok) {
                        renderErrorBox($errorBox, loaded.error, loaded.details);
                        notifyError(loaded.error || "Unable to load record.");
                    } else if (loaded.data) {
                        const mapped = typeof cfg.mapLoadedData === "function"
                            ? cfg.mapLoadedData(loaded.data)
                            : loaded.data;
                        formInstance.option("formData", $.extend(true, {}, formData, mapped));
                    }
                }
                if (typeof cfg.onShown === "function" && formInstance) {
                    cfg.onShown(formInstance, popupInstance);
                }
            },
            onHidden: function () {
                try {
                    popupInstance.dispose();
                } catch (_) {
                    // ignore dispose errors
                }
                host.remove();
            }
        }).dxPopup("instance");

        return {
            popup: popupInstance,
            getForm: function () { return formInstance; }
        };
    }

    function openDetailModal(options) {
        const cfg = options || {};
        const host = document.createElement("div");
        document.body.appendChild(host);
        let popupInstance = null;

        const toolbarItems = [];
        const allowedDetailActions = window.PermissionGuard
            ? window.PermissionGuard.filterActions(cfg.actions || [])
            : (cfg.actions || []);
        allowedDetailActions.forEach(function (act) {
            toolbarItems.push({
                widget: "dxButton",
                toolbar: "bottom",
                location: act.location || "before",
                options: {
                    text: act.text,
                    type: act.type || "normal",
                    stylingMode: act.stylingMode || "outlined",
                    onClick: function () {
                        if (act.closeOnClick !== false) {
                            popupInstance.hide();
                        }
                        if (typeof act.onClick === "function") {
                            act.onClick();
                        }
                    }
                }
            });
        });
        toolbarItems.push({
            widget: "dxButton",
            toolbar: "bottom",
            location: "after",
            options: {
                text: "Close",
                type: "default",
                stylingMode: "contained",
                onClick: function () {
                    popupInstance.hide();
                }
            }
        });

        popupInstance = $(host).dxPopup({
            visible: true,
            width: cfg.width || "min(780px, 95vw)",
            maxWidth: "96vw",
            height: "auto",
            maxHeight: "90vh",
            dragEnabled: true,
            hideOnOutsideClick: true,
            showTitle: true,
            showCloseButton: true,
            titleTemplate: buildTitleTemplate(cfg.title || "Details", cfg.subtitle || ""),
            toolbarItems: toolbarItems,
            contentTemplate: function (contentElement) {
                const $scrollContainer = $("<div>").appendTo(contentElement);
                $scrollContainer.dxScrollView({
                    width: "100%",
                    height: "100%",
                    showScrollbar: "onHover",
                    contentTemplate: function (scrollContent) {
                        const $sections = $("<div>").addClass("bsc-detail-sections").appendTo(scrollContent);
                        (cfg.sections || []).forEach(function (sec) {
                            const $card = $("<div>").addClass("bsc-detail-card").appendTo($sections);
                            if (sec.title) {
                                $("<h3>").addClass("bsc-detail-card-title").text(sec.title).appendTo($card);
                            }
                            const $grid = $("<div>").addClass("bsc-detail-grid").appendTo($card);
                            (sec.fields || []).forEach(function (f) {
                                const $item = $("<div>").addClass("bsc-detail-item").appendTo($grid);
                                $("<span>").addClass("bsc-detail-label").text(f.label || "").appendTo($item);
                                if (f.badgeClass) {
                                    const $val = $("<div>").addClass("bsc-detail-value").appendTo($item);
                                    $("<span>").addClass("badge " + f.badgeClass).text(f.value ?? "—").appendTo($val);
                                } else {
                                    $("<div>").addClass("bsc-detail-value").text(
                                        f.value === null || f.value === undefined || f.value === "" ? "—" : String(f.value)
                                    ).appendTo($item);
                                }
                            });
                        });
                    }
                });
            },
            onHidden: function () {
                try {
                    popupInstance.dispose();
                } catch (_) {
                    // ignore
                }
                host.remove();
            }
        }).dxPopup("instance");

        return popupInstance;
    }

    function canPermission(permission) {
        if (window.PermissionGuard) {
            return window.PermissionGuard.can(permission);
        }
        if (!permission) return true;
        if (window.bscAuth && typeof window.bscAuth.can === "function") {
            return window.bscAuth.can(permission);
        }
        return true;
    }

    function canAnyPermission(permissions) {
        if (window.PermissionGuard) {
            return window.PermissionGuard.canAny(permissions);
        }
        if (!permissions || !permissions.length) return true;
        if (window.bscAuth && typeof window.bscAuth.canAny === "function") {
            return window.bscAuth.canAny(permissions);
        }
        return true;
    }

    function createActionButtons(container, buttons) {
        const $group = $("<div>").addClass("bsc-action-group");
        let renderedCount = 0;
        const filtered = window.PermissionGuard
            ? window.PermissionGuard.filterActions(buttons || [])
            : (buttons || []);
        filtered.forEach(function (b) {
            if (!b || b.visible === false) return;
            if (!window.PermissionGuard) {
                if (b.permission && !canPermission(b.permission)) return;
                if (Array.isArray(b.anyPermissions) && b.anyPermissions.length && !canAnyPermission(b.anyPermissions)) return;
            }
            renderedCount++;
            const $btn = $("<button>")
                .attr("type", "button")
                .attr("title", b.title || b.text || "")
                .attr("aria-label", b.title || b.text || "")
                .addClass("bsc-action-btn " + (b.variant || ""))
                .text(b.text || "")
                .on("click", function (e) {
                    e.stopPropagation();
                    if (!b.disabled && typeof b.onClick === "function") b.onClick(e);
                });
            if (b.disabled) {
                $btn.prop("disabled", true);
            }
            $btn.appendTo($group);
        });
        if (renderedCount > 0) {
            $group.appendTo(container);
        }
    }

    function renderBadge(container, text, cls) {
        $("<span>")
            .addClass("badge " + (cls || "badge-good"))
            .text(text || "")
            .appendTo(container);
    }

    function downloadCsvFallback(fileName, columns, rows) {
        const header = (columns || []).map(c => '"' + String(c.caption || c.field || "").replace(/"/g, '""') + '"').join(",");
        const lines = [header];
        (rows || []).forEach(function (r) {
            const vals = (columns || []).map(function (c) {
                const raw = typeof c.formatter === "function" ? c.formatter(r) : r[c.field];
                const str = raw === null || raw === undefined ? "" : String(raw);
                return '"' + str.replace(/"/g, '""') + '"';
            });
            lines.push(vals.join(","));
        });
        const blob = new Blob(["\uFEFF" + lines.join("\r\n")], { type: "text/csv;charset=utf-8;" });
        const link = document.createElement("a");
        const url = URL.createObjectURL(blob);
        link.href = url;
        link.download = (fileName || "export") + ".csv";
        document.body.appendChild(link);
        link.click();
        link.remove();
        setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
    }

    function recordClientAudit(actionType, entityName, entityKey, summary) {
        try {
            if (!window.bscAuth || !window.bscAuth.isAuthenticated) return;
            const token = getAntiForgeryToken();
            if (!token) return;
            fetch("/Configuration/Audit/RecordClientActionJson", {
                method: "POST",
                credentials: "same-origin",
                headers: {
                    "Content-Type": "application/json; charset=utf-8",
                    "RequestVerificationToken": token,
                    "X-Requested-With": "XMLHttpRequest",
                    "X-Bsc-Ui-Trigger": "1",
                    "X-Bsc-Ui-Route": window.location.pathname || "/"
                },
                body: JSON.stringify({
                    actionType: actionType,
                    entityName: entityName,
                    entityKey: entityKey || "-",
                    module: "UI",
                    summary: summary || (actionType + " " + entityName)
                })
            }).catch(function () { /* non-blocking compliance beacon */ });
        } catch (_) {
            // ignore
        }
    }

    async function exportDataGridExcel(gridInstance, fileName, columnsFallback) {
        if (!gridInstance) return;
        const safeName = (fileName || "bsc-export").replace(/\.xlsx$/i, "");
        if (dx.excelExporter && window.ExcelJS && typeof window.ExcelJS.Workbook === "function" && typeof window.saveAs === "function") {
            const workbook = new window.ExcelJS.Workbook();
            const worksheet = workbook.addWorksheet("Data");
            await dx.excelExporter.exportDataGrid({
                component: gridInstance,
                worksheet: worksheet,
                autoFilterEnabled: true
            });
            const buffer = await workbook.xlsx.writeBuffer();
            window.saveAs(new Blob([buffer], { type: "application/octet-stream" }), safeName + ".xlsx");
            recordClientAudit("Export", safeName, null, "Exported DataGrid to Excel (" + safeName + ".xlsx)");
            notifySuccess("Excel export downloaded.");
            return;
        }
        const rows = gridInstance.getDataSource ? (gridInstance.getDataSource().items() || []) : [];
        const cols = columnsFallback || (gridInstance.getVisibleColumns ? gridInstance.getVisibleColumns().filter(c => !!c.dataField).map(c => ({ field: c.dataField, caption: c.caption || c.dataField })) : []);
        downloadCsvFallback(safeName, cols, rows);
        recordClientAudit("Export", safeName, null, "Exported DataGrid to CSV (" + safeName + ".csv)");
        notifySuccess("CSV export downloaded.");
    }

    async function exportDataGridPdf(gridInstance, fileName, title) {
        if (!gridInstance) return;
        const safeName = (fileName || "bsc-export").replace(/\.pdf$/i, "");
        const jsPdfCtor = (window.jspdf && window.jspdf.jsPDF) || window.jsPDF;
        if (dx.pdfExporter && typeof jsPdfCtor === "function") {
            const doc = new jsPdfCtor({ orientation: "landscape" });
            if (title) {
                doc.setFontSize(13);
                doc.text(String(title), 14, 14);
            }
            await dx.pdfExporter.exportDataGrid({
                jsPDFDocument: doc,
                component: gridInstance,
                topLeft: { x: 10, y: title ? 22 : 12 }
            });
            doc.save(safeName + ".pdf");
            recordClientAudit("Export", safeName, null, "Exported DataGrid to PDF (" + safeName + ".pdf)");
            notifySuccess("PDF export downloaded.");
            return;
        }
        const rows = gridInstance.getDataSource ? (gridInstance.getDataSource().items() || []) : [];
        const cols = gridInstance.getVisibleColumns
            ? gridInstance.getVisibleColumns().filter(c => !!c.dataField).map(c => ({ field: c.dataField, caption: c.caption || c.dataField }))
            : [];
        printRecords(title || safeName, cols, rows);
    }

    function printRecords(title, columns, rows) {
        recordClientAudit("Print", title || "Report", null, "Printed view: " + (title || "BSC Report"));
        const ths = (columns || []).map(c => "<th>" + escapeHtml(c.caption || c.field || "") + "</th>").join("");
        const trs = (rows || []).map(function (r) {
            const tds = (columns || []).map(function (c) {
                const raw = typeof c.formatter === "function" ? c.formatter(r) : r[c.field];
                return "<td>" + escapeHtml(raw === null || raw === undefined ? "—" : String(raw)) + "</td>";
            }).join("");
            return "<tr>" + tds + "</tr>";
        }).join("");
        const stamp = new Date().toLocaleString();
        const html = "<!doctype html><html><head><meta charset='utf-8'><title>" + escapeHtml(title || "Report") + "</title>" +
            "<style>body{font-family:system-ui,sans-serif;padding:24px;color:#0f172a;}h1{font-size:18px;margin:0 0 4px;}p{font-size:12px;color:#64748b;margin:0 0 14px;}" +
            "table{width:100%;border-collapse:collapse;font-size:12px;}th,td{border:1px solid #cbd5e1;padding:6px 8px;text-align:left;vertical-align:top;}th{background:#f1f5f9;font-weight:700;}</style>" +
            "</head><body><h1>" + escapeHtml(title || "BSC Report") + "</h1><p>Printed: " + escapeHtml(stamp) + "</p>" +
            "<table><thead><tr>" + ths + "</tr></thead><tbody>" + trs + "</tbody></table></body></html>";

        const iframe = document.createElement("iframe");
        iframe.style.position = "fixed";
        iframe.style.right = "0";
        iframe.style.bottom = "0";
        iframe.style.width = "0";
        iframe.style.height = "0";
        iframe.style.border = "0";
        document.body.appendChild(iframe);
        const doc = iframe.contentWindow.document;
        doc.open();
        doc.write(html);
        doc.close();
        setTimeout(function () {
            try {
                iframe.contentWindow.focus();
                iframe.contentWindow.print();
            } finally {
                setTimeout(function () { iframe.remove(); }, 1000);
            }
        }, 150);
    }

    window.bscCrud = {
        escapeHtml: escapeHtml,
        getAntiForgeryToken: getAntiForgeryToken,
        showLoading: showLoading,
        hideLoading: hideLoading,
        notifySuccess: notifySuccess,
        notifyError: notifyError,
        notify: notify,
        request: request,
        confirmAction: confirmAction,
        createDataStore: createDataStore,
        openFormModal: openFormModal,
        openDetailModal: openDetailModal,
        createActionButtons: createActionButtons,
        renderBadge: renderBadge,
        exportDataGridExcel: exportDataGridExcel,
        exportDataGridPdf: exportDataGridPdf,
        printRecords: printRecords,
        recordClientAudit: recordClientAudit,
        can: canPermission,
        canAny: canAnyPermission
    };
})(window, window.jQuery);
