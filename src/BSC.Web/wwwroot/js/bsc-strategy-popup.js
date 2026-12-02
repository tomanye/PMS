/* ==========================================================================
   BSC Reusable DevExpress 26.1.3 Strategy & Organization Popup Component
   Supports Add New, Edit Existing, and Read-Only View for:
   - "objective"  (Strategic Objective)
   - "initiative" (Strategic Initiative)
   - "orgUnit"    (Organizational Unit)
   ========================================================================== */
(function (window, $) {
    "use strict";

    if (!$ || !window.DevExpress || !window.bscCrud) {
        return;
    }

    const dx = window.DevExpress;
    const crud = window.bscCrud;

    const DEFAULT_PERSPECTIVES = [
        { value: 1, text: "Financial / የፋይናንስ (20%)" },
        { value: 2, text: "Customer / ተገልጋይ (20%)" },
        { value: 3, text: "Internal Process / የውስጥ አሰራር (40%)" },
        { value: 4, text: "Learning & Growth / መማማርና እድገት (20%)" }
    ];

    const DEFAULT_LEVELS = [
        { value: 1, text: "CEO / Enterprise" },
        { value: 2, text: "Deputy CEO" },
        { value: 3, text: "Executive" },
        { value: 4, text: "Directorate / Division" },
        { value: 5, text: "Department" },
        { value: 6, text: "Team" },
        { value: 7, text: "Branch" },
        { value: 8, text: "Individual" }
    ];

    const DEFAULT_INITIATIVE_STATUSES = [
        { value: 1, text: "Planned" },
        { value: 2, text: "In Progress" },
        { value: 3, text: "Completed" },
        { value: 4, text: "Delayed" },
        { value: 5, text: "Cancelled" }
    ];

    const DEFAULT_PRIORITIES = [
        { value: 1, text: "Low" },
        { value: 2, text: "Medium" },
        { value: 3, text: "High" },
        { value: 4, text: "Critical" }
    ];

    const DEFAULT_ORG_UNIT_TYPES = [
        "Organization",
        "Directorate",
        "Department",
        "Section",
        "Team",
        "Unit",
        "Branch",
        "Individual"
    ];

    function mapLevelToOrgUnitType(level) {
        switch (Number(level)) {
            case 1:
            case 2:
            case 3:
                return "Organization";
            case 4:
                return "Directorate";
            case 5:
                return "Department";
            case 6:
                return "Team";
            case 7:
                return "Branch";
            case 8:
                return "Individual";
            default:
                return "Department";
        }
    }

    function normalizeDateIso(value) {
        if (!value) return null;
        if (value instanceof Date && !isNaN(value.getTime())) {
            const y = value.getFullYear();
            const m = String(value.getMonth() + 1).padStart(2, "0");
            const d = String(value.getDate()).padStart(2, "0");
            return y + "-" + m + "-" + d;
        }
        return String(value).slice(0, 10);
    }

    function addYearsIso(years) {
        const dt = new Date();
        dt.setFullYear(dt.getFullYear() + years);
        return normalizeDateIso(dt);
    }

    function applyCustomRules(rules, customMap, fieldName) {
        const list = Array.isArray(rules) ? rules.slice() : [];
        if (customMap && Array.isArray(customMap[fieldName])) {
            customMap[fieldName].forEach(function (r) {
                list.push(r);
            });
        }
        return list;
    }

    function resolveEntityDescriptor(entityType, mode, lookups, customRules, formDataRef) {
        const isCreate = mode === "create";
        const isEdit = mode === "edit";
        const isView = mode === "view";

        if (entityType === "objective") {
            const maps = lookups.maps || [];
            const orgUnits = lookups.orgUnits || [];
            const perspectives = lookups.perspectives || DEFAULT_PERSPECTIVES;
            const employees = lookups.employees || [];
            return {
                width: "min(880px, 95vw)",
                defaultGetUrl: function (id) { return "/BSC/Objectives/GetJson?id=" + encodeURIComponent(id); },
                defaultSaveUrl: isCreate ? "/BSC/Objectives/CreateJson" : "/BSC/Objectives/UpdateJson",
                defaultTitle: isCreate
                    ? "Create Strategic Objective"
                    : (isView ? "View Strategic Objective" : "Edit Strategic Objective"),
                defaultSubtitle: isCreate
                    ? "Define balanced scorecard objective, weight, and tier alignment"
                    : "Strategic alignment, Amharic/English metadata, and target score",
                createDefaults: function () {
                    const defaultMap = maps[0];
                    const defaultUnit = orgUnits[0];
                    return {
                        id: 0,
                        strategyMapId: defaultMap ? defaultMap.id : null,
                        orgUnitId: defaultUnit ? defaultUnit.id : null,
                        perspective: 2,
                        hierarchyLevel: defaultUnit ? (defaultUnit.hierarchyLevel ?? defaultUnit.level ?? 4) : 4,
                        code: "",
                        title: "",
                        titleAm: "",
                        description: "",
                        descriptionAm: "",
                        weightPercent: 10,
                        targetScore: 100,
                        priority: 2,
                        startDate: null,
                        endDate: null,
                        ownerEmployeeId: "",
                        responsibleOwnerName: "",
                        isSupportingObjective: false,
                        approvalStatus: "Draft"
                    };
                },
                mapLoadedData: function (dto) {
                    return {
                        id: dto.id,
                        strategyMapId: dto.strategyMapId,
                        orgUnitId: dto.orgUnitId,
                        perspective: dto.perspective,
                        hierarchyLevel: dto.hierarchyLevel,
                        code: dto.code,
                        title: dto.title,
                        titleAm: dto.titleAm || "",
                        description: dto.description || "",
                        descriptionAm: dto.descriptionAm || "",
                        weightPercent: dto.weightPercent,
                        targetScore: dto.targetScore,
                        priority: dto.priority ?? 2,
                        startDate: dto.startDate || null,
                        endDate: dto.endDate || null,
                        ownerEmployeeId: dto.ownerEmployeeId || "",
                        responsibleOwnerName: dto.responsibleOwnerName || "",
                        isSupportingObjective: !!dto.isSupportingObjective,
                        approvalStatus: dto.approvalStatus || "Draft"
                    };
                },
                buildItems: function () {
                    return [
                        {
                            itemType: "group",
                            caption: "Strategic Context & Alignment",
                            colCount: 2,
                            items: [
                                {
                                    dataField: "code",
                                    label: { text: "Objective Code" },
                                    editorOptions: { placeholder: "e.g., OBJ-C-01", readOnly: isEdit || isView },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Objective code is required." },
                                        { type: "stringLength", max: 32, message: "Max 32 characters." }
                                    ], customRules, "code")
                                },
                                {
                                    dataField: "perspective",
                                    label: { text: "BSC Perspective" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: perspectives,
                                        valueExpr: perspectives[0] && perspectives[0].id !== undefined ? "id" : "value",
                                        displayExpr: function (item) {
                                            return item ? (item.label || item.text || item.name || "") : "";
                                        }
                                    },
                                    validationRules: applyCustomRules([{ type: "required", message: "Perspective is required." }], customRules, "perspective")
                                },
                                {
                                    dataField: "strategyMapId",
                                    label: { text: "Strategy Map" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: maps,
                                        valueExpr: "id",
                                        displayExpr: function (item) {
                                            return item ? (item.label || item.title || item.mapCode || "") : "";
                                        },
                                        searchEnabled: true
                                    },
                                    validationRules: applyCustomRules([{ type: "required", message: "Strategy map is required." }], customRules, "strategyMapId")
                                },
                                {
                                    dataField: "orgUnitId",
                                    label: { text: "Organizational Unit" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: orgUnits,
                                        valueExpr: "id",
                                        displayExpr: function (item) {
                                            return item ? (item.label || item.name || item.code || "") : "";
                                        },
                                        searchEnabled: true
                                    },
                                    validationRules: applyCustomRules([{ type: "required", message: "Organizational unit is required." }], customRules, "orgUnitId")
                                }
                            ]
                        },
                        {
                            itemType: "group",
                            caption: "Objective Definition & Bilingual Titles",
                            colCount: 2,
                            items: [
                                {
                                    dataField: "title",
                                    colSpan: 2,
                                    label: { text: "Objective Title (English)" },
                                    editorOptions: { placeholder: "Enter strategic objective title" },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Title is required." },
                                        { type: "stringLength", max: 300, message: "Max 300 characters." }
                                    ], customRules, "title")
                                },
                                {
                                    dataField: "titleAm",
                                    colSpan: 2,
                                    label: { text: "Objective Title (Amharic / አማርኛ)" },
                                    editorOptions: { placeholder: "የስትራቴጂክ ዓላማ ርዕስ" }
                                },
                                {
                                    dataField: "weightPercent",
                                    label: { text: "Weight (%)" },
                                    editorType: "dxNumberBox",
                                    editorOptions: { min: 0.01, max: 100, step: 0.5, format: "#,##0.##" },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Weight is required." },
                                        { type: "range", min: 0.01, max: 100, message: "Weight must be between 0.01 and 100." }
                                    ], customRules, "weightPercent")
                                },
                                {
                                    dataField: "targetScore",
                                    label: { text: "Target Score" },
                                    editorType: "dxNumberBox",
                                    editorOptions: { min: 0, max: 200, step: 1, format: "#,##0.##" },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Target score is required." },
                                        { type: "range", min: 0, max: 200, message: "Target score must be between 0 and 200." }
                                    ], customRules, "targetScore")
                                },
                                {
                                    dataField: "priority",
                                    label: { text: "Priority" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: lookups.priorities || DEFAULT_PRIORITIES,
                                        valueExpr: "value",
                                        displayExpr: "text"
                                    }
                                },
                                {
                                    dataField: "startDate",
                                    label: { text: "Start Date" },
                                    editorType: "dxDateBox",
                                    editorOptions: { displayFormat: "yyyy-MM-dd", type: "date", showClearButton: true }
                                },
                                {
                                    dataField: "endDate",
                                    label: { text: "End Date" },
                                    editorType: "dxDateBox",
                                    editorOptions: { displayFormat: "yyyy-MM-dd", type: "date", showClearButton: true },
                                    validationRules: applyCustomRules([
                                        {
                                            type: "custom",
                                            message: "End date must be on or after the start date.",
                                            validationCallback: function (e) {
                                                const data = formDataRef();
                                                const s = normalizeDateIso(data && data.startDate);
                                                const end = normalizeDateIso(e.value);
                                                if (!s || !end) return true;
                                                return end >= s;
                                            }
                                        }
                                    ], customRules, "endDate")
                                },
                                {
                                    dataField: "ownerEmployeeId",
                                    label: { text: "Owner Employee" },
                                    editorType: employees.length ? "dxSelectBox" : "dxTextBox",
                                    editorOptions: employees.length
                                        ? {
                                            dataSource: employees,
                                            valueExpr: "employeeId",
                                            displayExpr: function (item) {
                                                return item ? (item.employeeId + " — " + item.fullName) : "";
                                            },
                                            searchEnabled: true,
                                            showClearButton: true,
                                            placeholder: "Select owner..."
                                        }
                                        : { placeholder: "Optional Employee ID (e.g., 10000001)" }
                                },
                                {
                                    dataField: "responsibleOwnerName",
                                    label: { text: "Responsible Directorate / Lead" },
                                    editorOptions: { placeholder: "e.g., Corporate Strategy Office" }
                                },
                                {
                                    dataField: "approvalStatus",
                                    label: { text: "Workflow Approval Status" },
                                    visible: !isCreate,
                                    editorOptions: { readOnly: true }
                                },
                                {
                                    dataField: "isSupportingObjective",
                                    colSpan: isCreate ? 2 : 1,
                                    label: { text: "Supporting Objective (Cross-Team Alignment)" },
                                    editorType: "dxCheckBox"
                                },
                                {
                                    dataField: "description",
                                    colSpan: 2,
                                    label: { text: "Strategic Narrative / Description" },
                                    editorType: "dxTextArea",
                                    editorOptions: { minHeight: 80, autoResizeEnabled: true }
                                },
                                {
                                    dataField: "descriptionAm",
                                    colSpan: 2,
                                    label: { text: "Description (Amharic / ማብራሪያ)" },
                                    editorType: "dxTextArea",
                                    editorOptions: { minHeight: 70, autoResizeEnabled: true }
                                }
                            ]
                        }
                    ];
                },
                onFieldDataChanged: function (e, form) {
                    if (e.dataField === "orgUnitId" && e.value) {
                        const unit = orgUnits.find(function (u) { return u.id === e.value; });
                        if (unit && (unit.hierarchyLevel !== undefined || unit.level !== undefined)) {
                            form.updateData("hierarchyLevel", unit.hierarchyLevel ?? unit.level);
                        }
                    }
                    if (e.dataField === "ownerEmployeeId" && e.value && employees.length) {
                        const emp = employees.find(function (x) { return x.employeeId === e.value; });
                        if (emp && !form.option("formData").responsibleOwnerName) {
                            form.updateData("responsibleOwnerName", emp.fullName);
                        }
                    }
                },
                beforeSubmit: function (payload) {
                    const orgUnit = orgUnits.find(function (u) { return u.id === Number(payload.orgUnitId); });
                    const level = orgUnit ? Number(orgUnit.hierarchyLevel ?? orgUnit.level ?? 4) : Number(payload.hierarchyLevel ?? 4);
                    if (isCreate) {
                        return {
                            strategyMapId: Number(payload.strategyMapId),
                            orgUnitId: Number(payload.orgUnitId),
                            perspective: Number(payload.perspective),
                            hierarchyLevel: level,
                            code: String(payload.code || "").trim(),
                            title: String(payload.title || "").trim(),
                            description: payload.description ? String(payload.description).trim() : null,
                            weightPercent: Number(payload.weightPercent),
                            targetScore: Number(payload.targetScore),
                            ownerEmployeeId: payload.ownerEmployeeId ? String(payload.ownerEmployeeId).trim() : null,
                            isSupportingObjective: !!payload.isSupportingObjective,
                            titleAm: payload.titleAm ? String(payload.titleAm).trim() : null,
                            descriptionAm: payload.descriptionAm ? String(payload.descriptionAm).trim() : null,
                            responsibleOwnerName: payload.responsibleOwnerName ? String(payload.responsibleOwnerName).trim() : null,
                            priority: Number(payload.priority ?? 2),
                            startDate: normalizeDateIso(payload.startDate),
                            endDate: normalizeDateIso(payload.endDate)
                        };
                    }
                    return {
                        id: Number(payload.id),
                        strategyMapId: Number(payload.strategyMapId),
                        orgUnitId: Number(payload.orgUnitId),
                        perspective: Number(payload.perspective),
                        hierarchyLevel: level,
                        title: String(payload.title || "").trim(),
                        titleAm: payload.titleAm ? String(payload.titleAm).trim() : null,
                        description: payload.description ? String(payload.description).trim() : null,
                        descriptionAm: payload.descriptionAm ? String(payload.descriptionAm).trim() : null,
                        weightPercent: Number(payload.weightPercent),
                        targetScore: Number(payload.targetScore),
                        ownerEmployeeId: payload.ownerEmployeeId ? String(payload.ownerEmployeeId).trim() : null,
                        responsibleOwnerName: payload.responsibleOwnerName ? String(payload.responsibleOwnerName).trim() : null,
                        isSupportingObjective: !!payload.isSupportingObjective,
                        priority: Number(payload.priority ?? 2),
                        startDate: normalizeDateIso(payload.startDate),
                        endDate: normalizeDateIso(payload.endDate)
                    };
                }
            };
        }

        if (entityType === "initiative") {
            const objectives = lookups.objectives || [];
            const orgUnits = lookups.orgUnits || [];
            const statuses = lookups.statuses || DEFAULT_INITIATIVE_STATUSES;
            const priorities = lookups.priorities || DEFAULT_PRIORITIES;
            const employees = lookups.employees || [];
            return {
                width: "min(860px, 95vw)",
                defaultGetUrl: function (id) { return "/BSC/Initiatives/GetJson?id=" + encodeURIComponent(id); },
                defaultSaveUrl: isCreate ? "/BSC/Initiatives/CreateJson" : "/BSC/Initiatives/UpdateJson",
                defaultTitle: isCreate
                    ? "Create Strategic Initiative"
                    : (isView ? "View Strategic Initiative" : "Edit Strategic Initiative"),
                defaultSubtitle: isCreate
                    ? "Link strategic initiative to parent objective with timeline and budget"
                    : "Milestones, budget allocation, and progress tracking",
                createDefaults: function () {
                    const defaultObj = objectives[0];
                    const defaultUnit = orgUnits[0];
                    return {
                        id: 0,
                        objectiveId: defaultObj ? defaultObj.id : null,
                        responsibleOrgUnitId: defaultUnit ? defaultUnit.id : null,
                        code: "",
                        title: "",
                        titleAm: "",
                        startDate: normalizeDateIso(new Date()),
                        dueDate: addYearsIso(1),
                        budgetAmount: 0,
                        progressPercent: 0,
                        status: 1,
                        priority: 2,
                        ownerEmployeeId: "",
                        responsibleOwnerName: "",
                        description: "",
                        approvalStatus: "Draft"
                    };
                },
                mapLoadedData: function (dto) {
                    return {
                        id: dto.id,
                        objectiveId: dto.objectiveId,
                        responsibleOrgUnitId: dto.responsibleOrgUnitId ?? null,
                        code: dto.code,
                        title: dto.title,
                        titleAm: dto.titleAm || "",
                        startDate: dto.startDate,
                        dueDate: dto.dueDate,
                        budgetAmount: dto.budgetAmount,
                        progressPercent: dto.progressPercent,
                        status: dto.initiativeStatus ?? dto.status ?? 1,
                        priority: dto.priority ?? 2,
                        ownerEmployeeId: dto.ownerEmployeeId || "",
                        responsibleOwnerName: dto.responsibleOwnerName || "",
                        description: dto.description || "",
                        approvalStatus: dto.approvalStatus || "Draft"
                    };
                },
                buildItems: function () {
                    const items = [
                        {
                            itemType: "group",
                            caption: "Initiative Alignment & Metadata",
                            colCount: 2,
                            items: [
                                {
                                    dataField: "objectiveId",
                                    colSpan: 2,
                                    label: { text: "Related Strategic Objective" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: objectives,
                                        valueExpr: "id",
                                        displayExpr: function (item) {
                                            return item ? (item.label || item.title || item.code || "") : "";
                                        },
                                        searchEnabled: true
                                    },
                                    validationRules: applyCustomRules([{ type: "required", message: "Parent objective is required." }], customRules, "objectiveId")
                                },
                                {
                                    dataField: "code",
                                    label: { text: "Initiative Code" },
                                    editorOptions: { placeholder: "e.g., INIT-001", readOnly: isEdit || isView },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Initiative code is required." },
                                        { type: "stringLength", max: 32, message: "Max 32 characters." }
                                    ], customRules, "code")
                                },
                                {
                                    dataField: "budgetAmount",
                                    label: { text: "Allocated Budget (ETB)" },
                                    editorType: "dxNumberBox",
                                    editorOptions: { min: 0, format: "#,##0.##" },
                                    validationRules: applyCustomRules([
                                        { type: "range", min: 0, message: "Budget cannot be negative." }
                                    ], customRules, "budgetAmount")
                                },
                                {
                                    dataField: "title",
                                    colSpan: 2,
                                    label: { text: "Initiative Name (English)" },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Initiative name is required." },
                                        { type: "stringLength", max: 250, message: "Max 250 characters." }
                                    ], customRules, "title")
                                },
                                {
                                    dataField: "titleAm",
                                    colSpan: 2,
                                    label: { text: "Initiative Name (Amharic / አማርኛ)" }
                                }
                            ]
                        },
                        {
                            itemType: "group",
                            caption: "Schedule, Department, Ownership & Status",
                            colCount: 2,
                            items: [
                                {
                                    dataField: "startDate",
                                    label: { text: "Start Date" },
                                    editorType: "dxDateBox",
                                    editorOptions: { displayFormat: "yyyy-MM-dd", type: "date" },
                                    validationRules: applyCustomRules([{ type: "required", message: "Start date is required." }], customRules, "startDate")
                                },
                                {
                                    dataField: "dueDate",
                                    label: { text: "End / Due Date" },
                                    editorType: "dxDateBox",
                                    editorOptions: { displayFormat: "yyyy-MM-dd", type: "date" },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Due date is required." },
                                        {
                                            type: "custom",
                                            message: "Due date must be on or after the start date.",
                                            validationCallback: function (e) {
                                                const data = formDataRef();
                                                const s = normalizeDateIso(data && data.startDate);
                                                const d = normalizeDateIso(e.value);
                                                if (!s || !d) return true;
                                                return d >= s;
                                            }
                                        }
                                    ], customRules, "dueDate")
                                },
                                {
                                    dataField: "responsibleOrgUnitId",
                                    label: { text: "Responsible Department / Team" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: orgUnits,
                                        valueExpr: "id",
                                        displayExpr: function (item) {
                                            return item ? (item.label || item.name || item.code || "") : "";
                                        },
                                        searchEnabled: true,
                                        showClearButton: true,
                                        placeholder: "Select responsible dept/team..."
                                    }
                                },
                                {
                                    dataField: "ownerEmployeeId",
                                    label: { text: "Assigned Owner" },
                                    editorType: employees.length ? "dxSelectBox" : "dxTextBox",
                                    editorOptions: employees.length
                                        ? {
                                            dataSource: employees,
                                            valueExpr: "employeeId",
                                            displayExpr: function (item) {
                                                return item ? (item.employeeId + " — " + item.fullName) : "";
                                            },
                                            searchEnabled: true,
                                            showClearButton: true,
                                            placeholder: "Select owner..."
                                        }
                                        : { placeholder: "Optional Employee ID" }
                                },
                                {
                                    dataField: "responsibleOwnerName",
                                    label: { text: "Responsible Lead Label" },
                                    editorOptions: { placeholder: "Lead name or team coordinator" }
                                },
                                {
                                    dataField: "priority",
                                    label: { text: "Priority" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: priorities,
                                        valueExpr: "value",
                                        displayExpr: "text"
                                    }
                                },
                                {
                                    dataField: "status",
                                    label: { text: "Initiative Status" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: statuses,
                                        valueExpr: statuses[0] && statuses[0].id !== undefined ? "id" : "value",
                                        displayExpr: function (item) {
                                            return item ? (item.name || item.text || item.label || "") : "";
                                        }
                                    }
                                },
                                {
                                    dataField: "progressPercent",
                                    label: { text: "Progress (%)" },
                                    editorType: "dxNumberBox",
                                    editorOptions: { min: 0, max: 100, step: 5 },
                                    validationRules: applyCustomRules([
                                        { type: "range", min: 0, max: 100, message: "Progress must be 0 to 100." }
                                    ], customRules, "progressPercent")
                                },
                                {
                                    dataField: "approvalStatus",
                                    label: { text: "Workflow Approval Status" },
                                    visible: !isCreate,
                                    colSpan: 2,
                                    editorOptions: { readOnly: true }
                                },
                                {
                                    dataField: "description",
                                    colSpan: 2,
                                    label: { text: "Initiative Description & Deliverables" },
                                    editorType: "dxTextArea",
                                    editorOptions: { minHeight: 80, autoResizeEnabled: true }
                                }
                            ]
                        }
                    ];

                    return items;
                },
                onFieldDataChanged: function (e, form) {
                    if (e.dataField === "ownerEmployeeId" && e.value && employees.length) {
                        const emp = employees.find(function (x) { return x.employeeId === e.value; });
                        if (emp && !form.option("formData").responsibleOwnerName) {
                            form.updateData("responsibleOwnerName", emp.fullName);
                        }
                    }
                },
                beforeSubmit: function (payload) {
                    if (isCreate) {
                        return {
                            objectiveId: Number(payload.objectiveId),
                            code: String(payload.code || "").trim(),
                            title: String(payload.title || "").trim(),
                            startDate: normalizeDateIso(payload.startDate),
                            dueDate: normalizeDateIso(payload.dueDate),
                            budgetAmount: Number(payload.budgetAmount || 0),
                            ownerEmployeeId: payload.ownerEmployeeId ? String(payload.ownerEmployeeId).trim() : null,
                            description: payload.description ? String(payload.description).trim() : null,
                            responsibleOrgUnitId: payload.responsibleOrgUnitId ? Number(payload.responsibleOrgUnitId) : null,
                            priority: Number(payload.priority ?? 2),
                            status: Number(payload.status ?? 1),
                            progressPercent: Number(payload.progressPercent || 0),
                            titleAm: payload.titleAm ? String(payload.titleAm).trim() : null,
                            responsibleOwnerName: payload.responsibleOwnerName ? String(payload.responsibleOwnerName).trim() : null
                        };
                    }
                    return {
                        id: Number(payload.id),
                        objectiveId: Number(payload.objectiveId),
                        title: String(payload.title || "").trim(),
                        titleAm: payload.titleAm ? String(payload.titleAm).trim() : null,
                        startDate: normalizeDateIso(payload.startDate),
                        dueDate: normalizeDateIso(payload.dueDate),
                        budgetAmount: Number(payload.budgetAmount || 0),
                        progressPercent: Number(payload.progressPercent || 0),
                        status: Number(payload.status ?? 1),
                        ownerEmployeeId: payload.ownerEmployeeId ? String(payload.ownerEmployeeId).trim() : null,
                        responsibleOwnerName: payload.responsibleOwnerName ? String(payload.responsibleOwnerName).trim() : null,
                        description: payload.description ? String(payload.description).trim() : null,
                        responsibleOrgUnitId: payload.responsibleOrgUnitId ? Number(payload.responsibleOrgUnitId) : null,
                        priority: Number(payload.priority ?? 2)
                    };
                }
            };
        }

        if (entityType === "orgUnit") {
            const allUnits = lookups.orgUnits || [];
            const levels = lookups.levels || DEFAULT_LEVELS;
            const unitTypes = lookups.orgUnitTypes || DEFAULT_ORG_UNIT_TYPES;
            const employees = lookups.employees || [];
            return {
                width: "min(840px, 95vw)",
                defaultGetUrl: function (id) { return "/Configuration/Settings/GetOrgUnitJson?id=" + encodeURIComponent(id); },
                defaultSaveUrl: isCreate ? "/Configuration/Settings/CreateOrgUnitJson" : "/Configuration/Settings/UpdateOrgUnitJson",
                defaultTitle: isCreate
                    ? "Create Organizational Unit"
                    : (isView ? "View Organizational Unit" : "Edit Organizational Unit"),
                defaultSubtitle: isCreate
                    ? "Add an organization, directorate, department, section, team, unit, or branch node"
                    : "Hierarchy placement, structure type, cost center, and unit head",
                createDefaults: function () {
                    return {
                        id: 0,
                        code: "",
                        name: "",
                        level: 5,
                        orgUnitType: "Department",
                        parentId: null,
                        costCenter: "",
                        headEmployeeId: "",
                        location: "Addis Ababa HQ",
                        isBranch: false,
                        isActive: true
                    };
                },
                mapLoadedData: function (dto) {
                    const lvl = dto.hierarchyLevel ?? dto.level ?? 5;
                    return {
                        id: dto.id,
                        code: dto.code,
                        name: dto.name,
                        level: lvl,
                        orgUnitType: dto.orgUnitType || mapLevelToOrgUnitType(lvl),
                        parentId: dto.parentId ?? null,
                        costCenter: dto.costCenter || "",
                        headEmployeeId: dto.headEmployeeId || "",
                        location: dto.location || "",
                        isBranch: !!dto.isBranch,
                        isActive: dto.isActive !== undefined ? !!dto.isActive : true
                    };
                },
                buildItems: function () {
                    const currentData = formDataRef() || {};
                    const currentId = Number(currentData.id || 0);
                    const eligibleParents = allUnits.filter(function (u) { return Number(u.id) !== currentId; });
                    const items = [
                        {
                            itemType: "group",
                            caption: "Unit Identity & Hierarchy",
                            colCount: 2,
                            items: [
                                {
                                    dataField: "code",
                                    label: { text: "Unit Code" },
                                    editorOptions: { placeholder: "e.g., DIR-STRAT", readOnly: isEdit || isView },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Unit code is required." },
                                        { type: "stringLength", max: 32, message: "Max 32 characters." }
                                    ], customRules, "code")
                                },
                                {
                                    dataField: "costCenter",
                                    label: { text: "Cost Center" },
                                    editorOptions: { placeholder: "e.g., CORP01" },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Cost center is required." },
                                        { type: "stringLength", max: 32, message: "Max 32 characters." }
                                    ], customRules, "costCenter")
                                },
                                {
                                    dataField: "name",
                                    colSpan: 2,
                                    label: { text: "Organizational Unit Name" },
                                    editorOptions: { placeholder: "Enter full directorate/department/branch name" },
                                    validationRules: applyCustomRules([
                                        { type: "required", message: "Unit name is required." },
                                        { type: "stringLength", max: 200, message: "Max 200 characters." }
                                    ], customRules, "name")
                                },
                                {
                                    dataField: "level",
                                    label: { text: "Hierarchy Tier" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: levels,
                                        valueExpr: levels[0] && levels[0].id !== undefined ? "id" : "value",
                                        displayExpr: function (item) {
                                            return item ? (item.name || item.text || item.label || "") : "";
                                        }
                                    },
                                    validationRules: applyCustomRules([{ type: "required", message: "Hierarchy level is required." }], customRules, "level")
                                },
                                {
                                    dataField: "orgUnitType",
                                    label: { text: "Structure Category" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: unitTypes,
                                        placeholder: "Select category (Department, Directorate, Team...)"
                                    },
                                    validationRules: applyCustomRules([{ type: "required", message: "Structure category is required." }], customRules, "orgUnitType")
                                },
                                {
                                    dataField: "parentId",
                                    colSpan: 2,
                                    label: { text: "Parent Organizational Unit" },
                                    editorType: "dxSelectBox",
                                    editorOptions: {
                                        dataSource: eligibleParents,
                                        valueExpr: "id",
                                        displayExpr: function (item) {
                                            return item ? (item.code + " — " + item.name) : "";
                                        },
                                        showClearButton: true,
                                        searchEnabled: true,
                                        placeholder: "None (Top-Level Enterprise)"
                                    },
                                    validationRules: applyCustomRules([
                                        {
                                            type: "custom",
                                            message: "A unit cannot report to itself.",
                                            validationCallback: function (e) {
                                                const d = formDataRef();
                                                if (!e.value || !d || !d.id) return true;
                                                return Number(e.value) !== Number(d.id);
                                            }
                                        }
                                    ], customRules, "parentId")
                                }
                            ]
                        },
                        {
                            itemType: "group",
                            caption: "Leadership, Location & Status",
                            colCount: 2,
                            items: [
                                {
                                    dataField: "headEmployeeId",
                                    label: { text: "Head / Manager Employee" },
                                    editorType: employees.length ? "dxSelectBox" : "dxTextBox",
                                    editorOptions: employees.length
                                        ? {
                                            dataSource: employees,
                                            valueExpr: "employeeId",
                                            displayExpr: function (item) {
                                                return item ? (item.employeeId + " — " + item.fullName) : "";
                                            },
                                            searchEnabled: true,
                                            showClearButton: true,
                                            placeholder: "Select unit head..."
                                        }
                                        : { placeholder: "Optional Employee ID (8 digits)" }
                                },
                                {
                                    dataField: "location",
                                    label: { text: "Location / Region" },
                                    editorOptions: { placeholder: "Addis Ababa HQ" }
                                },
                                {
                                    dataField: "isBranch",
                                    label: { text: "Branch / Field Office" },
                                    editorType: "dxCheckBox"
                                }
                            ]
                        }
                    ];

                    if (!isCreate) {
                        items[1].items.push({
                            dataField: "isActive",
                            label: { text: "Active Unit Status" },
                            editorType: "dxSwitch",
                            editorOptions: { switchedOnText: "Active", switchedOffText: "Archived" }
                        });
                    }

                    return items;
                },
                onFieldDataChanged: function (e, form) {
                    if (e.dataField === "level" && e.value !== undefined) {
                        const suggested = mapLevelToOrgUnitType(e.value);
                        if (isCreate || !form.option("formData").orgUnitType) {
                            form.updateData("orgUnitType", suggested);
                        }
                        if (Number(e.value) === 7) {
                            form.updateData("isBranch", true);
                            form.updateData("orgUnitType", "Branch");
                        }
                    }
                },
                beforeSubmit: function (payload) {
                    const base = {
                        name: String(payload.name || "").trim(),
                        level: Number(payload.level ?? 5),
                        orgUnitType: payload.orgUnitType ? String(payload.orgUnitType).trim() : mapLevelToOrgUnitType(payload.level),
                        parentId: payload.parentId ? Number(payload.parentId) : null,
                        costCenter: String(payload.costCenter || "").trim().toUpperCase(),
                        headEmployeeId: payload.headEmployeeId ? String(payload.headEmployeeId).trim() : null,
                        location: payload.location ? String(payload.location).trim() : null,
                        isBranch: !!payload.isBranch
                    };
                    if (isCreate) {
                        return Object.assign({ code: String(payload.code || "").trim().toUpperCase() }, base);
                    }
                    return Object.assign({ id: Number(payload.id), isActive: payload.isActive !== false }, base);
                }
            };
        }

        throw new Error("Unsupported bscStrategyPopup entityType: " + entityType);
    }

    function checkPopupPermission(rule) {
        if (rule === undefined || rule === null) return true;
        if (typeof rule === "boolean") return rule;
        if (window.PermissionGuard) {
            return window.PermissionGuard.isAuthorized(Array.isArray(rule) ? { anyPermissions: rule } : rule);
        }
        if (Array.isArray(rule)) return crud.canAny(rule);
        if (typeof rule === "string") return crud.can(rule);
        return true;
    }

    function open(options) {
        const cfg = options || {};
        const entityType = cfg.entityType || "objective";
        let mode = cfg.readOnly ? "view" : (cfg.mode || (cfg.recordId ? "edit" : "create"));
        const perms = cfg.permissions || {};

        if (mode === "create" && (!checkPopupPermission(perms.create) || !checkPopupPermission(cfg.createPermission))) {
            crud.notifyError("Access denied: you do not have permission to create this record.");
            return null;
        }
        if (mode === "edit" && (!checkPopupPermission(perms.update) || !checkPopupPermission(cfg.editPermission))) {
            if (checkPopupPermission(perms.read) && checkPopupPermission(cfg.readPermission)) {
                mode = "view";
                crud.notify("Opened in read-only mode (Update permission required).", "warning", 3000);
            } else {
                crud.notifyError("Access denied: you do not have permission to edit or view this record.");
                return null;
            }
        }
        if (mode === "view" && (!checkPopupPermission(perms.read) || !checkPopupPermission(cfg.readPermission))) {
            crud.notifyError("Access denied: you do not have permission to view this record.");
            return null;
        }

        const isView = mode === "view";
        const lookups = cfg.lookups || {};
        const customRules = cfg.validationRules || cfg.customValidationRules || {};

        let activeFormData = {};
        const descriptor = resolveEntityDescriptor(entityType, mode, lookups, customRules, function () {
            return activeFormData;
        });

        const defaults = descriptor.createDefaults();
        if (cfg.initialData && typeof cfg.initialData === "object") {
            const mappedInitial = cfg.initialData.hierarchyLevel !== undefined && entityType === "orgUnit"
                ? descriptor.mapLoadedData(cfg.initialData)
                : (cfg.initialData.initiativeStatus !== undefined && entityType === "initiative"
                    ? descriptor.mapLoadedData(cfg.initialData)
                    : cfg.initialData);
            activeFormData = $.extend(true, {}, defaults, mappedInitial);
        } else {
            activeFormData = defaults;
        }
        if (cfg.recordId && !activeFormData.id) {
            activeFormData.id = cfg.recordId;
        }

        const recordId = cfg.recordId || activeFormData.id;
        const getUrl = cfg.getUrl !== undefined
            ? cfg.getUrl
            : (!isView || recordId ? (recordId ? descriptor.defaultGetUrl(recordId) : null) : null);
        const shouldFetchRemote = (mode === "edit" || mode === "view") && !!getUrl && !!recordId && cfg.fetchLatest !== false;

        const host = document.createElement("div");
        document.body.appendChild(host);

        const validationGroup = "bscStratPopup_" + entityType + "_" + Date.now();
        let popupInstance = null;
        let formInstance = null;
        let saveBtnInstance = null;
        let cancelBtnInstance = null;
        let $errorBox = null;
        let $loadingBar = null;
        let $loadingText = null;
        let isSubmitting = false;

        function setModalLoading(active, message) {
            if ($loadingBar) {
                $loadingBar.toggleClass("visible", !!active);
            }
            if ($loadingText && message) {
                $loadingText.text(message);
            }
            if (saveBtnInstance) saveBtnInstance.option("disabled", !!active);
            if (cancelBtnInstance) cancelBtnInstance.option("disabled", !!active);
        }

        function renderError(msg, details) {
            if (!$errorBox) return;
            $errorBox.empty();
            if (!msg && (!details || !details.length)) {
                $errorBox.hide();
                return;
            }
            $("<strong>").text(msg || "Validation Error").appendTo($errorBox);
            if (details && details.length) {
                const $ul = $("<ul>");
                details.forEach(function (d) { $("<li>").text(d).appendTo($ul); });
                $ul.appendTo($errorBox);
            }
            $errorBox.show();
        }

        async function handleSubmit() {
            if (isView || isSubmitting || !formInstance) return;
            const validation = formInstance.validate();
            if (!validation.isValid) {
                renderError("Please resolve the highlighted validation errors before saving.", []);
                crud.notifyError("Please complete all required fields.");
                return;
            }

            const rawData = $.extend(true, {}, formInstance.option("formData"));
            let payload = descriptor.beforeSubmit(rawData);
            if (typeof cfg.beforeSubmit === "function") {
                const customPayload = cfg.beforeSubmit(payload, rawData, formInstance);
                if (customPayload === false) return;
                if (customPayload && typeof customPayload === "object") {
                    payload = customPayload;
                }
            }

            isSubmitting = true;
            renderError(null, []);
            setModalLoading(true, mode === "create" ? "Creating record..." : "Saving changes...");

            try {
                let res;
                if (typeof cfg.saveCallback === "function") {
                    const cbResult = await cfg.saveCallback(payload, rawData, formInstance);
                    if (cbResult && cbResult.ok === false) {
                        res = { ok: false, error: cbResult.error || "Save failed.", details: cbResult.details || [], data: cbResult.data };
                    } else {
                        res = { ok: true, data: cbResult };
                    }
                } else {
                    const saveUrl = cfg.saveUrl || descriptor.defaultSaveUrl;
                    res = await crud.request(saveUrl, {
                        method: cfg.method || "POST",
                        body: payload,
                        uiAction: mode === "create" ? "Create" : "Update",
                        uiEntity: entityType,
                        showLoading: false,
                        notifyOnError: false
                    });
                }

                if (!res.ok) {
                    renderError(res.error, res.details);
                    crud.notifyError(res.details && res.details.length ? res.details[0] : res.error);
                    return;
                }

                crud.notifySuccess(cfg.successMessage || (res.data && res.data.message) || "Saved successfully.");
                popupInstance.hide();
                if (typeof cfg.onSaved === "function") {
                    await cfg.onSaved(res.data, payload);
                }
            } catch (ex) {
                const msg = ex && ex.message ? ex.message : "Unexpected error while saving.";
                renderError(msg, []);
                crud.notifyError(msg);
            } finally {
                isSubmitting = false;
                setModalLoading(false);
            }
        }

        const toolbarItems = [];
        if (isView) {
            const canSwitch = cfg.allowSwitchToEdit !== false &&
                checkPopupPermission(perms.update) &&
                (!cfg.editPermission || crud.can(cfg.editPermission));
            if (canSwitch && recordId) {
                toolbarItems.push({
                    widget: "dxButton",
                    toolbar: "bottom",
                    location: "before",
                    options: {
                        text: "Switch to Edit",
                        icon: "edit",
                        stylingMode: "outlined",
                        onClick: function () {
                            const currentSnapshot = formInstance ? $.extend(true, {}, formInstance.option("formData")) : activeFormData;
                            popupInstance.hide();
                            open(Object.assign({}, cfg, {
                                mode: "edit",
                                readOnly: false,
                                initialData: currentSnapshot,
                                fetchLatest: false
                            }));
                        }
                    }
                });
            }
            toolbarItems.push({
                widget: "dxButton",
                toolbar: "bottom",
                location: "after",
                options: {
                    text: "Close",
                    type: "default",
                    stylingMode: "contained",
                    onClick: function () { popupInstance.hide(); }
                }
            });
        } else {
            toolbarItems.push({
                widget: "dxButton",
                toolbar: "bottom",
                location: "after",
                options: {
                    text: cfg.cancelText || "Cancel",
                    stylingMode: "outlined",
                    onInitialized: function (e) { cancelBtnInstance = e.component; },
                    onClick: function () { if (!isSubmitting) popupInstance.hide(); }
                }
            });
            toolbarItems.push({
                widget: "dxButton",
                toolbar: "bottom",
                location: "after",
                options: {
                    text: cfg.submitText || (mode === "create" ? "Create Record" : "Save Changes"),
                    type: "default",
                    stylingMode: "contained",
                    validationGroup: validationGroup,
                    onInitialized: function (e) { saveBtnInstance = e.component; },
                    onClick: function () { handleSubmit(); }
                }
            });
        }

        const titleText = cfg.title || descriptor.defaultTitle;
        const subtitleText = cfg.subtitle || descriptor.defaultSubtitle;

        popupInstance = $(host).dxPopup({
            visible: true,
            width: cfg.width || descriptor.width,
            maxWidth: "96vw",
            height: "auto",
            maxHeight: "90vh",
            dragEnabled: true,
            resizeEnabled: true,
            hideOnOutsideClick: isView,
            showTitle: true,
            showCloseButton: true,
            titleTemplate: function (el) {
                const $wrap = $("<div>").addClass("bsc-modal-title-wrap");
                $("<div>").addClass("bsc-modal-title-main").text(titleText).appendTo($wrap);
                if (subtitleText) {
                    $("<div>").addClass("bsc-modal-title-sub").text(subtitleText).appendTo($wrap);
                }
                $wrap.appendTo(el);
            },
            toolbarItems: toolbarItems,
            contentTemplate: function (contentElement) {
                const $scroll = $("<div>").appendTo(contentElement);
                $scroll.dxScrollView({
                    width: "100%",
                    height: "100%",
                    showScrollbar: "onHover",
                    contentTemplate: function (scrollContent) {
                        const $body = $("<div>").addClass("bsc-popup-body").appendTo(scrollContent);
                        $loadingBar = $("<div>").addClass("bsc-popup-loading").appendTo($body);
                        const $indicator = $("<div>").appendTo($loadingBar);
                        $indicator.dxLoadIndicator({ width: 22, height: 22, visible: true });
                        $loadingText = $("<span>").text("Loading...").appendTo($loadingBar);
                        $errorBox = $("<div>").addClass("bsc-modal-error").attr("role", "alert").appendTo($body);
                        const $formHost = $("<div>").appendTo($body);
                        formInstance = $formHost.dxForm({
                            formData: activeFormData,
                            readOnly: isView,
                            labelMode: "outside",
                            showRequiredMark: !isView,
                            showOptionalMark: false,
                            showColonAfterLabel: false,
                            colCount: 1,
                            validationGroup: validationGroup,
                            items: descriptor.buildItems(),
                            onFieldDataChanged: function (e) {
                                activeFormData = formInstance ? formInstance.option("formData") : activeFormData;
                                if (typeof descriptor.onFieldDataChanged === "function" && formInstance) {
                                    descriptor.onFieldDataChanged(e, formInstance);
                                }
                            },
                            onEditorEnterKey: function () {
                                if (!isView) handleSubmit();
                            }
                        }).dxForm("instance");
                    }
                });
            },
            onShown: async function () {
                if (shouldFetchRemote && formInstance) {
                    setModalLoading(true, "Loading latest record details...");
                    const res = await crud.request(getUrl, {
                        method: "GET",
                        showLoading: false,
                        notifyOnError: false
                    });
                    setModalLoading(false);
                    if (!res.ok) {
                        renderError(res.error || "Unable to load record.", res.details);
                        crud.notifyError(res.error || "Unable to load record.");
                    } else if (res.data) {
                        activeFormData = $.extend(true, {}, defaults, descriptor.mapLoadedData(res.data));
                        formInstance.option("formData", activeFormData);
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
                    // ignore
                }
                host.remove();
            }
        }).dxPopup("instance");

        return {
            popup: popupInstance,
            getForm: function () { return formInstance; }
        };
    }

    window.bscStrategyPopup = {
        open: open,
        PERSPECTIVES: DEFAULT_PERSPECTIVES,
        ORG_LEVELS: DEFAULT_LEVELS,
        INITIATIVE_STATUSES: DEFAULT_INITIATIVE_STATUSES,
        PRIORITIES: DEFAULT_PRIORITIES,
        ORG_UNIT_TYPES: DEFAULT_ORG_UNIT_TYPES
    };
})(window, window.jQuery);
