/* ==========================================================================
   BSC Enterprise Centralized PermissionGuard Utility Component
   Wraps interactive DOM, jQuery, and DevExpress 26.1 UI elements to
   automatically hide or disable controls when the active session lacks
   the required CRUD permissions or roles.
   ========================================================================== */
(function (window, document) {
    "use strict";

    function normalizeList(input) {
        if (!input) return [];
        if (Array.isArray(input)) {
            return input.map(function (v) { return String(v || "").trim(); }).filter(Boolean);
        }
        return String(input)
            .split(/[,|;]/)
            .map(function (v) { return v.trim(); })
            .filter(Boolean);
    }

    function getAuth() {
        return window.bscAuth || null;
    }

    function isAuthenticated() {
        var auth = getAuth();
        return !!(auth && auth.isAuthenticated);
    }

    function hasPermission(permission) {
        var auth = getAuth();
        if (!auth || !auth.isAuthenticated) return false;
        if (!permission) return true;
        return typeof auth.can === "function" ? !!auth.can(permission) : false;
    }

    function hasAny(permissions) {
        var list = normalizeList(permissions);
        if (list.length === 0) return isAuthenticated();
        var auth = getAuth();
        if (!auth || !auth.isAuthenticated) return false;
        if (typeof auth.canAny === "function") return !!auth.canAny(list);
        for (var i = 0; i < list.length; i++) {
            if (hasPermission(list[i])) return true;
        }
        return false;
    }

    function hasAll(permissions) {
        var list = normalizeList(permissions);
        if (list.length === 0) return isAuthenticated();
        if (!isAuthenticated()) return false;
        for (var i = 0; i < list.length; i++) {
            if (!hasPermission(list[i])) return false;
        }
        return true;
    }

    function hasRole(roles) {
        var list = normalizeList(roles);
        if (list.length === 0) return isAuthenticated();
        var auth = getAuth();
        if (!auth || !auth.isAuthenticated || typeof auth.hasRole !== "function") return false;
        for (var i = 0; i < list.length; i++) {
            if (auth.hasRole(list[i])) return true;
        }
        return false;
    }

    function canCrud(modulePrefix, action) {
        if (!modulePrefix || !action) return false;
        var act = String(action).trim();
        var normalized = act.charAt(0).toUpperCase() + act.slice(1);
        return hasPermission(String(modulePrefix).trim() + "." + normalized);
    }

    function isAuthorized(rule) {
        if (!rule) return true;
        if (typeof rule === "string") return hasPermission(rule);
        if (typeof rule === "function") return !!rule(PermissionGuard);

        if (rule.permission && !hasPermission(rule.permission)) return false;
        if (rule.requirePermission && !hasPermission(rule.requirePermission)) return false;

        var anyList = rule.anyPermissions || rule.requireAny;
        if (anyList && !hasAny(anyList)) return false;

        var allList = rule.allPermissions || rule.requireAll;
        if (allList && !hasAll(allList)) return false;

        var roleRule = rule.role || rule.roles || rule.requireRole;
        if (roleRule && !hasRole(roleRule)) return false;

        if (typeof rule.predicate === "function" && !rule.predicate(PermissionGuard)) return false;
        return true;
    }

    function applyToDomElement(el, allowed, opts) {
        if (!el || el.nodeType !== 1) return el;
        var mode = (opts && opts.mode) || el.getAttribute("data-permission-mode") || "hide";
        var removeOnDeny = !!(opts && opts.removeOnDeny);

        if (!allowed) {
            if (removeOnDeny || mode === "remove") {
                if (el.parentNode) el.parentNode.removeChild(el);
                return null;
            }
            if (mode === "disable") {
                el.setAttribute("disabled", "disabled");
                el.setAttribute("aria-disabled", "true");
                el.setAttribute("data-permission-denied", "true");
                el.classList.add("bsc-permission-disabled");
                return el;
            }
            if (!Object.prototype.hasOwnProperty.call(el.dataset, "bscPrevDisplay")) {
                el.dataset.bscPrevDisplay = el.style.display || "";
            }
            el.style.display = "none";
            el.setAttribute("aria-hidden", "true");
            el.setAttribute("data-permission-denied", "true");
            return el;
        }

        if (mode === "disable") {
            el.removeAttribute("disabled");
            el.removeAttribute("aria-disabled");
            el.classList.remove("bsc-permission-disabled");
        } else {
            if (Object.prototype.hasOwnProperty.call(el.dataset, "bscPrevDisplay")) {
                el.style.display = el.dataset.bscPrevDisplay;
            } else if (el.style.display === "none") {
                el.style.display = "";
            }
            el.removeAttribute("aria-hidden");
        }
        el.removeAttribute("data-permission-denied");
        return el;
    }

    /**
     * Wraps a DOM element, jQuery element, selector, DevExpress button/toolbar config,
     * or element factory callback with automatic permission enforcement.
     */
    function wrap(target, ruleOrOptions) {
        var opts = typeof ruleOrOptions === "string"
            ? { permission: ruleOrOptions }
            : (ruleOrOptions || {});
        var allowed = isAuthorized(opts);

        if (typeof target === "function") {
            return allowed ? target() : null;
        }

        if (typeof target === "string") {
            var nodes = document.querySelectorAll(target);
            for (var i = 0; i < nodes.length; i++) {
                applyToDomElement(nodes[i], allowed, opts);
            }
            return nodes;
        }

        if (window.jQuery && target instanceof window.jQuery) {
            target.each(function (_, node) {
                applyToDomElement(node, allowed, opts);
            });
            return target;
        }

        if (target && target.nodeType === 1) {
            return applyToDomElement(target, allowed, opts);
        }

        if (target && typeof target === "object") {
            var mode = opts.mode || "hide";
            var cloned = Object.assign({}, target);
            if (!allowed) {
                if (mode === "disable") {
                    cloned.disabled = true;
                } else {
                    cloned.visible = false;
                }
            }
            return cloned;
        }

        return null;
    }

    function filterActions(actions) {
        if (!Array.isArray(actions)) return [];
        return actions.filter(function (item) {
            if (!item) return false;
            if (item.visible === false) return false;
            return isAuthorized(item);
        });
    }

    function applyDomGuards(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var selector = "[data-permission], [data-any-permission], [data-all-permissions], [data-role]";
        var nodes = scope.querySelectorAll(selector);
        for (var i = 0; i < nodes.length; i++) {
            var el = nodes[i];
            var allowed = isAuthorized({
                permission: el.getAttribute("data-permission"),
                anyPermissions: el.getAttribute("data-any-permission"),
                allPermissions: el.getAttribute("data-all-permissions"),
                role: el.getAttribute("data-role")
            });
            applyToDomElement(el, allowed, {
                mode: el.getAttribute("data-permission-mode") || "hide"
            });
        }
    }

    function init() {
        applyDomGuards(document);
        if (typeof window.MutationObserver === "function" && document.body) {
            var observer = new window.MutationObserver(function (mutations) {
                for (var i = 0; i < mutations.length; i++) {
                    var added = mutations[i].addedNodes;
                    for (var j = 0; j < added.length; j++) {
                        var n = added[j];
                        if (n && n.nodeType === 1) {
                            if (n.matches && n.matches("[data-permission], [data-any-permission], [data-all-permissions], [data-role]")) {
                                var ok = isAuthorized({
                                    permission: n.getAttribute("data-permission"),
                                    anyPermissions: n.getAttribute("data-any-permission"),
                                    allPermissions: n.getAttribute("data-all-permissions"),
                                    role: n.getAttribute("data-role")
                                });
                                applyToDomElement(n, ok, { mode: n.getAttribute("data-permission-mode") || "hide" });
                            }
                            applyDomGuards(n);
                        }
                    }
                }
            });
            observer.observe(document.body, { childList: true, subtree: true });
        }
    }

    document.addEventListener("bsc:permissions-updated", function () {
        applyDomGuards(document);
    });

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }

    var PermissionGuard = {
        isAuthenticated: isAuthenticated,
        hasPermission: hasPermission,
        can: hasPermission,
        hasAny: hasAny,
        canAny: hasAny,
        hasAll: hasAll,
        canAll: hasAll,
        hasRole: hasRole,
        canCrud: canCrud,
        isAuthorized: isAuthorized,
        wrap: wrap,
        filterActions: filterActions,
        applyDomGuards: applyDomGuards
    };

    window.PermissionGuard = PermissionGuard;
})(window, document);
