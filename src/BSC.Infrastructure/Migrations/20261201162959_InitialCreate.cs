using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BSC.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261201162959_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "aud");

        migrationBuilder.EnsureSchema(
            name: "org");

        migrationBuilder.EnsureSchema(
            name: "bsc");

        migrationBuilder.EnsureSchema(
            name: "evl");

        migrationBuilder.EnsureSchema(
            name: "cfg");

        migrationBuilder.EnsureSchema(
            name: "kpi");

        migrationBuilder.EnsureSchema(
            name: "fbk");

        migrationBuilder.EnsureSchema(
            name: "rpt");

        migrationBuilder.CreateTable(
            name: "AccessReviews",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ReviewCampaign = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                SubjectUserId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                SubjectUserName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                ScopeSummary = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                RolesCsv = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Decision = table.Column<int>(type: "int", nullable: false),
                ReviewerUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Justification = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccessReviews", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ActingDelegations",
            schema: "org",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PrincipalEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                DelegateEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RoleName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                StartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ActingDelegations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalHistory",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ApprovalRequestId = table.Column<long>(type: "bigint", nullable: false),
                Sequence = table.Column<int>(type: "int", nullable: false),
                ActorId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Action = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                FromStatus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ToStatus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TaskLevel = table.Column<int>(type: "int", nullable: true),
                Comments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                AttachmentPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                PreviousEntrySha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                PayloadSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalHistory", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalMatrixRules",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RuleName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Priority = table.Column<int>(type: "int", nullable: false),
                SubjectType = table.Column<int>(type: "int", nullable: true),
                HierarchyLevel = table.Column<int>(type: "int", nullable: true),
                Perspective = table.Column<int>(type: "int", nullable: true),
                MinRiskSeverity = table.Column<int>(type: "int", nullable: true),
                MinWeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                ApprovalLevels = table.Column<int>(type: "int", nullable: false),
                RoutingMode = table.Column<int>(type: "int", nullable: false),
                ApproverRoleCsv = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                ApproverEmployeeCsv = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                SlaHoursPerLevel = table.Column<int>(type: "int", nullable: false),
                EscalationRoleName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                RequireSignatureOnFinalLevel = table.Column<bool>(type: "bit", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalMatrixRules", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalRequests",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SubjectType = table.Column<int>(type: "int", nullable: false),
                SubjectEntityId = table.Column<long>(type: "bigint", nullable: false),
                SubjectLabel = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: true),
                SubmittedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                CurrentLevel = table.Column<int>(type: "int", nullable: false),
                TotalLevels = table.Column<int>(type: "int", nullable: false),
                RoutingMode = table.Column<int>(type: "int", nullable: false),
                RequestedPermissionKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                LevelDueAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                FinalDecisionBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CancellationReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SignatureCaptured = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalRequests", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                EmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: true),
                TenantId = table.Column<long>(type: "bigint", nullable: true),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                FullName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                AccessFailedCount = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ActorId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                UserName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                EntityName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                EntityKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                ActionType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                HttpMethod = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                RequestPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Module = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                HttpStatusCode = table.Column<int>(type: "int", nullable: true),
                Succeeded = table.Column<bool>(type: "bit", nullable: false),
                ClientIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                ChangesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Branches",
            schema: "org",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BranchCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                NameAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ZoneId = table.Column<long>(type: "bigint", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: true),
                TenantId = table.Column<long>(type: "bigint", nullable: true),
                BranchStatus = table.Column<int>(type: "int", nullable: false),
                OperationalType = table.Column<int>(type: "int", nullable: false),
                BranchManagerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                FunctionalManagerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                City = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                PhysicalAddress = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                OpeningDate = table.Column<DateOnly>(type: "date", nullable: true),
                ContactPhone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                ContactEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Branches", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BranchRegions",
            schema: "org",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                NameAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CoordinatorEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BranchRegions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BranchZones",
            schema: "org",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RegionId = table.Column<long>(type: "bigint", nullable: false),
                Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                NameAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ZoneManagerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BranchZones", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CalibrationSessions",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SessionName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                ReportingPeriodId = table.Column<long>(type: "bigint", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                FacilitatorEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                ScheduledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                SessionStatus = table.Column<int>(type: "int", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalibrationSessions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Competencies",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                NameAm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                Cluster = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                ProficiencyScale = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Competencies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CompetencyRatings",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                ReportingPeriodId = table.Column<long>(type: "bigint", nullable: false),
                CompetencyCatalogItemId = table.Column<long>(type: "bigint", nullable: false),
                RatingOutOf5 = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                RatedByEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Comments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                RatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CompetencyRatings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Currencies",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                IsoCode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Symbol = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Currencies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DiscussionThreads",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SubjectType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                SubjectEntityId = table.Column<long>(type: "bigint", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: true),
                Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                CreatedByEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                IsLocked = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DiscussionThreads", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DocumentRetentionPolicies",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PolicyName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                AppliesToCategory = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                RetentionMonths = table.Column<int>(type: "int", nullable: false),
                DisposalAction = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                RequiresLegalApprovalToDispose = table.Column<bool>(type: "bit", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentRetentionPolicies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeCheckIns",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                ManagerEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                CheckInDate = table.Column<DateOnly>(type: "date", nullable: false),
                PeriodLabel = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                Mood = table.Column<int>(type: "int", nullable: false),
                WinsSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                ChallengesSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                SupportNeeded = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                ManagerResponse = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CheckInStatus = table.Column<int>(type: "int", nullable: false),
                RespondedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeCheckIns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Employees",
            schema: "org",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                FullName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Email = table.Column<string>(type: "nvarchar(max)", nullable: false),
                JobTitle = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                TenantId = table.Column<long>(type: "bigint", nullable: true),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SupervisorId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                LifecycleStatus = table.Column<int>(type: "int", nullable: false),
                HireDate = table.Column<DateOnly>(type: "date", nullable: true),
                SeparationDate = table.Column<DateOnly>(type: "date", nullable: true),
                LeaveStartDate = table.Column<DateOnly>(type: "date", nullable: true),
                LeaveEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Employees", x => x.Id);
                table.UniqueConstraint("AK_Employees_EmployeeId", x => x.EmployeeId);
            });

        migrationBuilder.CreateTable(
            name: "EnterpriseSystemSettings",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                OrganizationNameAm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                OrganizationNameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                ThemeKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                EnforceSamePerspectiveCascade = table.Column<bool>(type: "bit", nullable: false),
                AllowManyToManyAlignment = table.Column<bool>(type: "bit", nullable: false),
                MaxCascadeDepth = table.Column<int>(type: "int", nullable: false),
                DefaultInverseMode = table.Column<int>(type: "int", nullable: false),
                ExcellentMinPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                GoodMinPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                SatisfactoryMinPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                NeedsImprovementMinPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                MaxClampPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                DefaultCalendarMode = table.Column<int>(type: "int", nullable: false),
                FiscalStartEthMonth = table.Column<int>(type: "int", nullable: false),
                FiscalStartEthDay = table.Column<int>(type: "int", nullable: false),
                FiscalEndEthMonth = table.Column<int>(type: "int", nullable: false),
                FiscalEndEthDay = table.Column<int>(type: "int", nullable: false),
                ActivePlanYearLabel = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                RequireMultiLevelPlanApproval = table.Column<bool>(type: "bit", nullable: false),
                RequireEvidenceForKpiApproval = table.Column<bool>(type: "bit", nullable: false),
                EmailAlertsEnabled = table.Column<bool>(type: "bit", nullable: false),
                InAppAlertsEnabled = table.Column<bool>(type: "bit", nullable: false),
                AutoEscalateCriticalKpis = table.Column<bool>(type: "bit", nullable: false),
                EscalationThresholdPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                DefaultLanguage = table.Column<int>(type: "int", nullable: false),
                NumberFormatLocale = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                DefaultDashboardLens = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                DefaultExportFormat = table.Column<int>(type: "int", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EnterpriseSystemSettings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EpdmsRecords",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Cadence = table.Column<int>(type: "int", nullable: false),
                CalendarYear = table.Column<int>(type: "int", nullable: false),
                CalendarMonth = table.Column<int>(type: "int", nullable: false),
                FiscalQuarter = table.Column<int>(type: "int", nullable: false),
                DeliverableTitle = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PlannedValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                ActualValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                AchievementPercent = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                CoachingNotes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ReviewerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SignedByEmployee = table.Column<bool>(type: "bit", nullable: false),
                SignedByEmployeeAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EpdmsRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EthiopianHolidays",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                NameAm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                EthMonth = table.Column<int>(type: "int", nullable: false),
                EthDay = table.Column<int>(type: "int", nullable: false),
                IsPublicHoliday = table.Column<bool>(type: "bit", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EthiopianHolidays", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FeatureFlags",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                FeatureKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                RolloutPercentage = table.Column<int>(type: "int", nullable: false),
                AllowedRolesCsv = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeatureFlags", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Feedback360Cycles",
            schema: "fbk",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SubjectEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                FiscalYearLabel = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OpensAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ClosesAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                IsAnonymous = table.Column<bool>(type: "bit", nullable: false),
                CycleStatus = table.Column<int>(type: "int", nullable: false),
                WeightedComposite = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Feedback360Cycles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "HrisSnapshots",
            schema: "org",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SourceSystem = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                ExternalEmployeeId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                JobTitle = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                PositionCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Grade = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                OrgUnitCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ManagerExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CostCenter = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                EmploymentType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                SnapshotJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                SyncedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                AppliedToEmployeeMaster = table.Column<bool>(type: "bit", nullable: false),
                AppliedException = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HrisSnapshots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "IndividualDevelopmentPlans",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                ManagerEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                MentorEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                CompetencyCatalogItemId = table.Column<long>(type: "bigint", nullable: true),
                FiscalYearLabel = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                DevelopmentGoal = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                PlannedActions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                TargetDate = table.Column<DateOnly>(type: "date", nullable: true),
                PlanStatus = table.Column<int>(type: "int", nullable: false),
                ProgressPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                ProgressNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IndividualDevelopmentPlans", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "IntegrationOutbox",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EventType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                RetryCount = table.Column<int>(type: "int", nullable: false),
                LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IntegrationOutbox", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "KpiDefinitions",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                NameAm = table.Column<string>(type: "nvarchar(350)", maxLength: 350, nullable: true),
                FormulaDescription = table.Column<string>(type: "nvarchar(max)", nullable: true),
                FormulaExpression = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                NumeratorLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                DenominatorLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                ObjectiveId = table.Column<long>(type: "bigint", nullable: false),
                ScorecardId = table.Column<long>(type: "bigint", nullable: true),
                ParentKpiId = table.Column<long>(type: "bigint", nullable: true),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ResponsibleOwnerName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                UnitOfMeasure = table.Column<string>(type: "nvarchar(max)", nullable: false),
                MeasurementType = table.Column<int>(type: "int", nullable: false),
                AggregationMethod = table.Column<int>(type: "int", nullable: false),
                DecimalPrecision = table.Column<int>(type: "int", nullable: false),
                MinAllowableValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                MaxAllowableValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Polarity = table.Column<int>(type: "int", nullable: false),
                InverseCalcMode = table.Column<int>(type: "int", nullable: false),
                ReportingFrequency = table.Column<int>(type: "int", nullable: false),
                InheritRulesFromParent = table.Column<bool>(type: "bit", nullable: false),
                WeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                BaselineValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                AnnualTargetValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                RangeMinValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                RangeMaxValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                VersionNumber = table.Column<int>(type: "int", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KpiDefinitions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "KpiDefinitionVersions",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                KpiDefinitionId = table.Column<long>(type: "bigint", nullable: false),
                VersionNumber = table.Column<int>(type: "int", nullable: false),
                MeasurementType = table.Column<int>(type: "int", nullable: false),
                Polarity = table.Column<int>(type: "int", nullable: false),
                WeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                AnnualTargetValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                FormulaExpression = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                ChangeReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KpiDefinitionVersions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "KpiQuarterlyTargets",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                KpiDefinitionId = table.Column<long>(type: "bigint", nullable: false),
                PlanYearLabel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                BaselineValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                Q1Target = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                Q2Target = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                Q3Target = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                Q4Target = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                HalfYearCumulativeTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                AnnualTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                ResponsibleOwnerName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                Q1Actual = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q2Actual = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q3Actual = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q4Actual = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q1Numerator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q1Denominator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q2Numerator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q2Denominator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q3Numerator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q3Denominator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q4Numerator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                Q4Denominator = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KpiQuarterlyTargets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MeasurementUnits",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MeasurementUnits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationPreferences",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                InAppEnabled = table.Column<bool>(type: "bit", nullable: false),
                EmailEnabled = table.Column<bool>(type: "bit", nullable: false),
                SmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                DigestFrequency = table.Column<int>(type: "int", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationPreferences", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Notifications",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RecipientEmployeeId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Category = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsRead = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notifications", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationTemplates",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                TemplateKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Language = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                Channel = table.Column<int>(type: "int", nullable: false),
                Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationTemplates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrgUnits",
            schema: "org",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                OrgUnitType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ParentId = table.Column<long>(type: "bigint", nullable: true),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                HeadEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Location = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsBranch = table.Column<bool>(type: "bit", nullable: false),
                TenantId = table.Column<long>(type: "bigint", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrgUnits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PerformanceEvaluations",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                ReportingPeriodId = table.Column<long>(type: "bigint", nullable: false),
                WorkflowStatus = table.Column<int>(type: "int", nullable: false),
                KpiCompositePercent = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                CompetencyScoreOutOf5 = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                FinalScoreOutOf5 = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                ProratedWeightFactor = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                Bucket207010 = table.Column<int>(type: "int", nullable: false),
                IsLockedApproved = table.Column<bool>(type: "bit", nullable: false),
                SupervisorId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecondLineApproverId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DevelopmentPlanNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PerformanceEvaluations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PerspectiveWeights",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                StrategyMapId = table.Column<long>(type: "bigint", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: true),
                Perspective = table.Column<int>(type: "int", nullable: false),
                AmharicName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                EnglishName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                WeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                AllowLocalOverride = table.Column<bool>(type: "bit", nullable: false),
                MinGovernanceWeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                MaxGovernanceWeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PerspectiveWeights", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PipPlans",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SourceEvaluationId = table.Column<long>(type: "bigint", nullable: true),
                EmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                FiscalYearFrom = table.Column<DateOnly>(type: "date", nullable: false),
                FiscalYearTo = table.Column<DateOnly>(type: "date", nullable: false),
                Period = table.Column<int>(type: "int", nullable: false),
                SupervisorId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                DeficiencySummary = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CoachingObjective = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TargetAchievementThresholdPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                AcknowledgementDeadlineUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                EmployeeApproved = table.Column<bool>(type: "bit", nullable: false),
                EmployeeApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                SecondLineApprovedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecondLineApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                WorkflowStatus = table.Column<int>(type: "int", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PipPlans", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlanImportBatches",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                SheetName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                StrategyMapId = table.Column<long>(type: "bigint", nullable: false),
                ParsedRowCount = table.Column<int>(type: "int", nullable: false),
                ImportedObjectivesCount = table.Column<int>(type: "int", nullable: false),
                ImportedKpisCount = table.Column<int>(type: "int", nullable: false),
                ImportedInitiativesCount = table.Column<int>(type: "int", nullable: false),
                WarningCount = table.Column<int>(type: "int", nullable: false),
                ImportedBy = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanImportBatches", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlanningCycles",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CycleCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                TitleAm = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                TitleEn = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                EthiopianYearLabel = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                IsMultiYear = table.Column<bool>(type: "bit", nullable: false),
                CurrentVersionNumber = table.Column<int>(type: "int", nullable: false),
                WorkflowStatus = table.Column<int>(type: "int", nullable: false),
                ReviewedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ApprovedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanningCycles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RatingScaleBands",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Score = table.Column<int>(type: "int", nullable: false),
                MinPercentInclusive = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                MaxPercentInclusive = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                Label = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ColorHex = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RatingScaleBands", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RecognitionAwards",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                AwardedByEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                AwardType = table.Column<int>(type: "int", nullable: false),
                Points = table.Column<int>(type: "int", nullable: false),
                Citation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                AwardedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecognitionAwards", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ReportingPeriods",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Frequency = table.Column<int>(type: "int", nullable: false),
                FiscalYearLabel = table.Column<string>(type: "nvarchar(max)", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                IsClosed = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportingPeriods", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ReportTemplates",
            schema: "rpt",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                ReportType = table.Column<int>(type: "int", nullable: false),
                FilterOrgUnitId = table.Column<long>(type: "bigint", nullable: true),
                FilterPerspective = table.Column<int>(type: "int", nullable: true),
                FilterObjectiveId = table.Column<long>(type: "bigint", nullable: true),
                FilterKpiId = table.Column<long>(type: "bigint", nullable: true),
                FilterReportingPeriodId = table.Column<long>(type: "bigint", nullable: true),
                GroupByField = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                AggregationMode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                IsShared = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportTemplates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RoleCompetencyProfiles",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RoleName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                CompetencyCatalogItemId = table.Column<long>(type: "bigint", nullable: false),
                RequiredLevel = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                IsCritical = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoleCompetencyProfiles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Scorecards",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsTemplate = table.Column<bool>(type: "bit", nullable: false),
                TemplateName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SourceTemplateId = table.Column<long>(type: "bigint", nullable: true),
                ParentScorecardId = table.Column<long>(type: "bigint", nullable: true),
                StrategyMapId = table.Column<long>(type: "bigint", nullable: true),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                FiscalYearFrom = table.Column<DateOnly>(type: "date", nullable: false),
                FiscalYearTo = table.Column<DateOnly>(type: "date", nullable: false),
                Period = table.Column<int>(type: "int", nullable: false),
                WorkflowStatus = table.Column<int>(type: "int", nullable: false),
                EmployeeRejectionReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                HrResolutionNote = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecondLineApprovedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecondLineApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Scorecards", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SoDRules",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PermissionKeyA = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                PermissionKeyB = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Severity = table.Column<int>(type: "int", nullable: false),
                Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SoDRules", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "StandardKpis",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Perspective = table.Column<string>(type: "nvarchar(max)", nullable: false),
                KpiName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Formula = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Unit = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Frequency = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Direction = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StandardKpis", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "StandardObjectives",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Perspective = table.Column<string>(type: "nvarchar(max)", nullable: false),
                StrategicTheme = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ObjectiveName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StandardObjectives", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "StrategyMaps",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                MapCode = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TitleAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                VisionStatement = table.Column<string>(type: "nvarchar(max)", nullable: false),
                VisionStatementAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                MissionStatement = table.Column<string>(type: "nvarchar(max)", nullable: false),
                MissionStatementAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PrimaryTheme = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                CostCenter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                FiscalYearFrom = table.Column<DateOnly>(type: "date", nullable: false),
                FiscalYearTo = table.Column<DateOnly>(type: "date", nullable: false),
                Period = table.Column<int>(type: "int", nullable: false),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ParentStrategyMapId = table.Column<long>(type: "bigint", nullable: true),
                PlanningCycleId = table.Column<long>(type: "bigint", nullable: true),
                EthiopianYearLabel = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PlanStatus = table.Column<int>(type: "int", nullable: false),
                IsActiveBlueprint = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StrategyMaps", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SystemApiClients",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ClientName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                ApiKeyPrefix = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                ApiKeySha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ScopesCsv = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                LastUsedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemApiClients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Tenants",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                TenantCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                NameAm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                PrimaryContactEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                HostDomain = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                DefaultLanguage = table.Column<string>(type: "nvarchar(max)", nullable: false),
                DefaultFiscalYearLabel = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                IsDefault = table.Column<bool>(type: "bit", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tenants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UserCalendarPreferences",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                PreferredCalendarMode = table.Column<int>(type: "int", nullable: false),
                PreferredLanguage = table.Column<int>(type: "int", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserCalendarPreferences", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WindowGates",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                GateCode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                FiscalYearLabel = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OpensAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ClosesAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                IsManuallyLocked = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WindowGates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalTasks",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ApprovalRequestId = table.Column<long>(type: "bigint", nullable: false),
                Level = table.Column<int>(type: "int", nullable: false),
                AssigneeRoleName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                AssigneeEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                ActionedByEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ActionedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Comments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                AttachmentPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                DueAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DelegatedFromEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                EscalationReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalTasks", x => x.Id);
                table.ForeignKey(
                    name: "FK_ApprovalTasks_ApprovalRequests_ApprovalRequestId",
                    column: x => x.ApprovalRequestId,
                    principalSchema: "aud",
                    principalTable: "ApprovalRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CalibrationAdjustments",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CalibrationSessionId = table.Column<long>(type: "bigint", nullable: false),
                EvaluationId = table.Column<long>(type: "bigint", nullable: false),
                OriginalFinalScoreOutOf5 = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                AdjustedFinalScoreOutOf5 = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                Justification = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalibrationAdjustments", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalibrationAdjustments_CalibrationSessions_CalibrationSessionId",
                    column: x => x.CalibrationSessionId,
                    principalSchema: "evl",
                    principalTable: "CalibrationSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CompetencyLevels",
            schema: "cfg",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CompetencyCatalogItemId = table.Column<long>(type: "bigint", nullable: false),
                LevelNumber = table.Column<int>(type: "int", nullable: false),
                LevelName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                Descriptor = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CompetencyLevels", x => x.Id);
                table.ForeignKey(
                    name: "FK_CompetencyLevels_Competencies_CompetencyCatalogItemId",
                    column: x => x.CompetencyCatalogItemId,
                    principalSchema: "cfg",
                    principalTable: "Competencies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DiscussionComments",
            schema: "aud",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DiscussionThreadId = table.Column<long>(type: "bigint", nullable: false),
                AuthorEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                MentionsCsv = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                EditedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DiscussionComments", x => x.Id);
                table.ForeignKey(
                    name: "FK_DiscussionComments_DiscussionThreads_DiscussionThreadId",
                    column: x => x.DiscussionThreadId,
                    principalSchema: "aud",
                    principalTable: "DiscussionThreads",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CheckInFollowUps",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CheckInId = table.Column<long>(type: "bigint", nullable: false),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Action = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CheckInFollowUps", x => x.Id);
                table.ForeignKey(
                    name: "FK_CheckInFollowUps_EmployeeCheckIns_CheckInId",
                    column: x => x.CheckInId,
                    principalSchema: "evl",
                    principalTable: "EmployeeCheckIns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Feedback360Invitations",
            schema: "fbk",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CycleId = table.Column<long>(type: "bigint", nullable: false),
                RaterEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RaterEmail = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RaterCategory = table.Column<int>(type: "int", nullable: false),
                InviteToken = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                OverallScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                Comments = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Feedback360CycleId = table.Column<long>(type: "bigint", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Feedback360Invitations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Feedback360Invitations_Feedback360Cycles_Feedback360CycleId",
                    column: x => x.Feedback360CycleId,
                    principalSchema: "fbk",
                    principalTable: "Feedback360Cycles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "KpiPerformanceRecords",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                KpiDefinitionId = table.Column<long>(type: "bigint", nullable: false),
                ReportingPeriodId = table.Column<long>(type: "bigint", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                BaselineValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                TargetValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                ActualValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                NumeratorActual = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                DenominatorActual = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                AchievementPercent = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                RatingScore = table.Column<int>(type: "int", nullable: false),
                WeightedScore = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                PerformanceStatus = table.Column<int>(type: "int", nullable: false),
                PerformanceTier = table.Column<int>(type: "int", nullable: false),
                ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                WorkflowStage = table.Column<int>(type: "int", nullable: false),
                EvidenceFilePath = table.Column<string>(type: "nvarchar(max)", nullable: true),
                EvidenceNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReviewedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReviewerComments = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KpiPerformanceRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_KpiPerformanceRecords_KpiDefinitions_KpiDefinitionId",
                    column: x => x.KpiDefinitionId,
                    principalSchema: "kpi",
                    principalTable: "KpiDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PipProgressReviews",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PipPlanId = table.Column<long>(type: "bigint", nullable: false),
                AchievedPercent = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PipProgressReviews", x => x.Id);
                table.ForeignKey(
                    name: "FK_PipProgressReviews_PipPlans_PipPlanId",
                    column: x => x.PipPlanId,
                    principalSchema: "evl",
                    principalTable: "PipPlans",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlanImportRowLogs",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PlanImportBatchId = table.Column<long>(type: "bigint", nullable: false),
                RowNumber = table.Column<int>(type: "int", nullable: false),
                PerspectiveLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                ObjectiveTitle = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                KpiTitle = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                ResponsibleOwner = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                ImportStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanImportRowLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlanImportRowLogs_PlanImportBatches_PlanImportBatchId",
                    column: x => x.PlanImportBatchId,
                    principalSchema: "bsc",
                    principalTable: "PlanImportBatches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlanVersionSnapshots",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PlanningCycleId = table.Column<long>(type: "bigint", nullable: false),
                VersionNumber = table.Column<int>(type: "int", nullable: false),
                ChangeSummary = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanVersionSnapshots", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlanVersionSnapshots_PlanningCycles_PlanningCycleId",
                    column: x => x.PlanningCycleId,
                    principalSchema: "cfg",
                    principalTable: "PlanningCycles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeBscEligibilities",
            schema: "evl",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                EvaluationPeriodId = table.Column<long>(type: "bigint", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                CostCenter = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                EligibilityStatus = table.Column<int>(type: "int", nullable: false),
                ExclusionReason = table.Column<int>(type: "int", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                EffectiveTo = table.Column<DateOnly>(type: "date", nullable: false),
                ActiveDaysInPeriod = table.Column<int>(type: "int", nullable: false),
                TotalPeriodDays = table.Column<int>(type: "int", nullable: false),
                ProratedWeightFactor = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                Justification = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                ApprovedByUserId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                IsSystemDerived = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeBscEligibilities", x => x.Id);
                table.CheckConstraint("CK_EmployeeBscEligibilities_ActiveDays", "ActiveDaysInPeriod >= 0 AND TotalPeriodDays >= 1 AND ActiveDaysInPeriod <= TotalPeriodDays");
                table.CheckConstraint("CK_EmployeeBscEligibilities_Dates", "EffectiveTo >= EffectiveFrom");
                table.ForeignKey(
                    name: "FK_EmployeeBscEligibilities_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "org",
                    principalTable: "Employees",
                    principalColumn: "EmployeeId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeBscEligibilities_OrgUnits_OrgUnitId",
                    column: x => x.OrgUnitId,
                    principalSchema: "org",
                    principalTable: "OrgUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeBscEligibilities_ReportingPeriods_EvaluationPeriodId",
                    column: x => x.EvaluationPeriodId,
                    principalSchema: "cfg",
                    principalTable: "ReportingPeriods",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ScheduledReports",
            schema: "rpt",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ReportTemplateId = table.Column<long>(type: "bigint", nullable: false),
                CronExpression = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ExportFormat = table.Column<int>(type: "int", nullable: false),
                RecipientEmailsCsv = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                LastRunAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledReports", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScheduledReports_ReportTemplates_ReportTemplateId",
                    column: x => x.ReportTemplateId,
                    principalSchema: "rpt",
                    principalTable: "ReportTemplates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "StrategicObjectives",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                StrategyMapId = table.Column<long>(type: "bigint", nullable: false),
                ThemeId = table.Column<long>(type: "bigint", nullable: true),
                Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TitleAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                DescriptionAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Perspective = table.Column<int>(type: "int", nullable: false),
                OrgUnitId = table.Column<long>(type: "bigint", nullable: false),
                HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ResponsibleOwnerName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                IsSupportingObjective = table.Column<bool>(type: "bit", nullable: false),
                WeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                TargetScore = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                Priority = table.Column<int>(type: "int", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                ReviewedBy = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReviewerComments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StrategicObjectives", x => x.Id);
                table.ForeignKey(
                    name: "FK_StrategicObjectives_StrategyMaps_StrategyMapId",
                    column: x => x.StrategyMapId,
                    principalSchema: "bsc",
                    principalTable: "StrategyMaps",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StrategicThemes",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                StrategyMapId = table.Column<long>(type: "bigint", nullable: false),
                Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Perspective = table.Column<int>(type: "int", nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StrategicThemes", x => x.Id);
                table.ForeignKey(
                    name: "FK_StrategicThemes_StrategyMaps_StrategyMapId",
                    column: x => x.StrategyMapId,
                    principalSchema: "bsc",
                    principalTable: "StrategyMaps",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "StrategyMapCauseLinks",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                StrategyMapId = table.Column<long>(type: "bigint", nullable: false),
                FromObjectiveId = table.Column<long>(type: "bigint", nullable: false),
                ToObjectiveId = table.Column<long>(type: "bigint", nullable: false),
                HypothesisNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StrategyMapCauseLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_StrategyMapCauseLinks_StrategyMaps_StrategyMapId",
                    column: x => x.StrategyMapId,
                    principalSchema: "bsc",
                    principalTable: "StrategyMaps",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EvidenceDocuments",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                VersionNumber = table.Column<int>(type: "int", nullable: false),
                DocumentStatus = table.Column<int>(type: "int", nullable: false),
                AccessLevel = table.Column<int>(type: "int", nullable: false),
                ChecksumSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                LegalHold = table.Column<bool>(type: "bit", nullable: false),
                RetentionPolicyId = table.Column<long>(type: "bigint", nullable: true),
                CheckedOutByEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                CheckedOutAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DocumentCategory = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                DisposeAfterUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                KpiPerformanceRecordId = table.Column<long>(type: "bigint", nullable: false),
                FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                UploadedBy = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EvidenceDocuments", x => x.Id);
                table.ForeignKey(
                    name: "FK_EvidenceDocuments_KpiPerformanceRecords_KpiPerformanceRecordId",
                    column: x => x.KpiPerformanceRecordId,
                    principalSchema: "kpi",
                    principalTable: "KpiPerformanceRecords",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Initiatives",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ObjectiveId = table.Column<long>(type: "bigint", nullable: false),
                ResponsibleOrgUnitId = table.Column<long>(type: "bigint", nullable: true),
                Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TitleAm = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ResponsibleOwnerName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                BudgetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                ProgressPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                InitiativeStatus = table.Column<int>(type: "int", nullable: false),
                Priority = table.Column<int>(type: "int", nullable: false),
                ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                ReviewedBy = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReviewerComments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Initiatives", x => x.Id);
                table.ForeignKey(
                    name: "FK_Initiatives_StrategicObjectives_ObjectiveId",
                    column: x => x.ObjectiveId,
                    principalSchema: "bsc",
                    principalTable: "StrategicObjectives",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ObjectiveCascadeLinks",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ParentObjectiveId = table.Column<long>(type: "bigint", nullable: false),
                ChildObjectiveId = table.Column<long>(type: "bigint", nullable: false),
                Perspective = table.Column<int>(type: "int", nullable: false),
                ContributionWeightPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                AlignmentNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                InheritMeasurementRules = table.Column<bool>(type: "bit", nullable: false),
                AllowLocalTargetOverride = table.Column<bool>(type: "bit", nullable: false),
                ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                ApprovedBy = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReviewerComments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ObjectiveCascadeLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_ObjectiveCascadeLinks_StrategicObjectives_ChildObjectiveId",
                    column: x => x.ChildObjectiveId,
                    principalSchema: "bsc",
                    principalTable: "StrategicObjectives",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ObjectiveCascadeLinks_StrategicObjectives_ParentObjectiveId",
                    column: x => x.ParentObjectiveId,
                    principalSchema: "bsc",
                    principalTable: "StrategicObjectives",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RisksAndIssues",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ObjectiveId = table.Column<long>(type: "bigint", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                MitigationPlan = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CorrectiveAction = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                Severity = table.Column<int>(type: "int", nullable: false),
                RiskStatus = table.Column<int>(type: "int", nullable: false),
                OwnerEmployeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RisksAndIssues", x => x.Id);
                table.ForeignKey(
                    name: "FK_RisksAndIssues_StrategicObjectives_ObjectiveId",
                    column: x => x.ObjectiveId,
                    principalSchema: "bsc",
                    principalTable: "StrategicObjectives",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EvidenceAccessLogs",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EvidenceDocumentId = table.Column<long>(type: "bigint", nullable: false),
                Action = table.Column<int>(type: "int", nullable: false),
                ActorId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                WasAllowed = table.Column<bool>(type: "bit", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                ClientIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EvidenceAccessLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_EvidenceAccessLogs_EvidenceDocuments_EvidenceDocumentId",
                    column: x => x.EvidenceDocumentId,
                    principalSchema: "kpi",
                    principalTable: "EvidenceDocuments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EvidenceDocumentVersions",
            schema: "kpi",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EvidenceDocumentId = table.Column<long>(type: "bigint", nullable: false),
                VersionNumber = table.Column<int>(type: "int", nullable: false),
                FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                ChecksumSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                UploadedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ChangeNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                IsCurrent = table.Column<bool>(type: "bit", nullable: false),
                UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EvidenceDocumentVersions", x => x.Id);
                table.ForeignKey(
                    name: "FK_EvidenceDocumentVersions_EvidenceDocuments_EvidenceDocumentId",
                    column: x => x.EvidenceDocumentId,
                    principalSchema: "kpi",
                    principalTable: "EvidenceDocuments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ActionPlanItems",
            schema: "bsc",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                InitiativeId = table.Column<long>(type: "bigint", nullable: false),
                Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                AssigneeEmployeeId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                ActionStatus = table.Column<int>(type: "int", nullable: false),
                DeliverableNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevisedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RevisionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ActionPlanItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_ActionPlanItems_Initiatives_InitiativeId",
                    column: x => x.InitiativeId,
                    principalSchema: "bsc",
                    principalTable: "Initiatives",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccessReviews_ReviewCampaign_SubjectUserId",
            schema: "aud",
            table: "AccessReviews",
            columns: new[] { "ReviewCampaign", "SubjectUserId" });

        migrationBuilder.CreateIndex(
            name: "IX_ActionPlanItems_InitiativeId",
            schema: "bsc",
            table: "ActionPlanItems",
            column: "InitiativeId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalHistory_ApprovalRequestId_Sequence",
            schema: "aud",
            table: "ApprovalHistory",
            columns: new[] { "ApprovalRequestId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRequests_Status_LevelDueAtUtc",
            schema: "aud",
            table: "ApprovalRequests",
            columns: new[] { "Status", "LevelDueAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRequests_SubjectType_SubjectEntityId_Status",
            schema: "aud",
            table: "ApprovalRequests",
            columns: new[] { "SubjectType", "SubjectEntityId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalTasks_ApprovalRequestId_Level",
            schema: "aud",
            table: "ApprovalTasks",
            columns: new[] { "ApprovalRequestId", "Level" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalTasks_AssigneeEmployeeId_Status",
            schema: "aud",
            table: "ApprovalTasks",
            columns: new[] { "AssigneeEmployeeId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true,
            filter: "[NormalizedName] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true,
            filter: "[NormalizedUserName] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_ActorId_OccurredAtUtc",
            schema: "aud",
            table: "AuditLogs",
            columns: new[] { "ActorId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_EntityName_OccurredAtUtc",
            schema: "aud",
            table: "AuditLogs",
            columns: new[] { "EntityName", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_OccurredAtUtc",
            schema: "aud",
            table: "AuditLogs",
            column: "OccurredAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Branches_BranchCode",
            schema: "org",
            table: "Branches",
            column: "BranchCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Branches_ZoneId_BranchStatus",
            schema: "org",
            table: "Branches",
            columns: new[] { "ZoneId", "BranchStatus" });

        migrationBuilder.CreateIndex(
            name: "IX_BranchRegions_Code",
            schema: "org",
            table: "BranchRegions",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BranchZones_RegionId_Code",
            schema: "org",
            table: "BranchZones",
            columns: new[] { "RegionId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CalibrationAdjustments_CalibrationSessionId_EvaluationId",
            schema: "evl",
            table: "CalibrationAdjustments",
            columns: new[] { "CalibrationSessionId", "EvaluationId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CheckInFollowUps_CheckInId",
            schema: "evl",
            table: "CheckInFollowUps",
            column: "CheckInId");

        migrationBuilder.CreateIndex(
            name: "IX_Competencies_Code",
            schema: "cfg",
            table: "Competencies",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CompetencyLevels_CompetencyCatalogItemId_LevelNumber",
            schema: "cfg",
            table: "CompetencyLevels",
            columns: new[] { "CompetencyCatalogItemId", "LevelNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CompetencyRatings_EmployeeId_ReportingPeriodId_CompetencyCatalogItemId",
            schema: "evl",
            table: "CompetencyRatings",
            columns: new[] { "EmployeeId", "ReportingPeriodId", "CompetencyCatalogItemId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DiscussionComments_DiscussionThreadId",
            schema: "aud",
            table: "DiscussionComments",
            column: "DiscussionThreadId");

        migrationBuilder.CreateIndex(
            name: "IX_DiscussionThreads_SubjectType_SubjectEntityId",
            schema: "aud",
            table: "DiscussionThreads",
            columns: new[] { "SubjectType", "SubjectEntityId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeBscEligibilities_EligibilityStatus",
            schema: "evl",
            table: "EmployeeBscEligibilities",
            column: "EligibilityStatus");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeBscEligibilities_EmployeeId",
            schema: "evl",
            table: "EmployeeBscEligibilities",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeBscEligibilities_OrgUnitId",
            schema: "evl",
            table: "EmployeeBscEligibilities",
            column: "OrgUnitId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeBscEligibilities_Period_Employee",
            schema: "evl",
            table: "EmployeeBscEligibilities",
            columns: new[] { "EvaluationPeriodId", "EmployeeId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeBscEligibilities_Period_OrgUnit_Status",
            schema: "evl",
            table: "EmployeeBscEligibilities",
            columns: new[] { "EvaluationPeriodId", "OrgUnitId", "EligibilityStatus" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeCheckIns_EmployeeId_CheckInDate",
            schema: "evl",
            table: "EmployeeCheckIns",
            columns: new[] { "EmployeeId", "CheckInDate" });

        migrationBuilder.CreateIndex(
            name: "IX_Employees_EmployeeId",
            schema: "org",
            table: "Employees",
            column: "EmployeeId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EthiopianHolidays_EthMonth_EthDay",
            schema: "cfg",
            table: "EthiopianHolidays",
            columns: new[] { "EthMonth", "EthDay" });

        migrationBuilder.CreateIndex(
            name: "IX_EvidenceAccessLogs_EvidenceDocumentId_OccurredAtUtc",
            schema: "kpi",
            table: "EvidenceAccessLogs",
            columns: new[] { "EvidenceDocumentId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_EvidenceDocuments_DocumentStatus_DisposeAfterUtc",
            schema: "kpi",
            table: "EvidenceDocuments",
            columns: new[] { "DocumentStatus", "DisposeAfterUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_EvidenceDocuments_KpiPerformanceRecordId",
            schema: "kpi",
            table: "EvidenceDocuments",
            column: "KpiPerformanceRecordId");

        migrationBuilder.CreateIndex(
            name: "IX_EvidenceDocumentVersions_EvidenceDocumentId_VersionNumber",
            schema: "kpi",
            table: "EvidenceDocumentVersions",
            columns: new[] { "EvidenceDocumentId", "VersionNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FeatureFlags_FeatureKey",
            schema: "cfg",
            table: "FeatureFlags",
            column: "FeatureKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Feedback360Invitations_Feedback360CycleId",
            schema: "fbk",
            table: "Feedback360Invitations",
            column: "Feedback360CycleId");

        migrationBuilder.CreateIndex(
            name: "IX_HrisSnapshots_SourceSystem_ExternalEmployeeId",
            schema: "org",
            table: "HrisSnapshots",
            columns: new[] { "SourceSystem", "ExternalEmployeeId" });

        migrationBuilder.CreateIndex(
            name: "IX_IndividualDevelopmentPlans_EmployeeId_FiscalYearLabel",
            schema: "evl",
            table: "IndividualDevelopmentPlans",
            columns: new[] { "EmployeeId", "FiscalYearLabel" });

        migrationBuilder.CreateIndex(
            name: "IX_Initiatives_ObjectiveId",
            schema: "bsc",
            table: "Initiatives",
            column: "ObjectiveId");

        migrationBuilder.CreateIndex(
            name: "IX_IntegrationOutbox_ProcessedAtUtc_OccurredAtUtc",
            schema: "aud",
            table: "IntegrationOutbox",
            columns: new[] { "ProcessedAtUtc", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_KpiDefinitions_Code",
            schema: "kpi",
            table: "KpiDefinitions",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_KpiDefinitionVersions_KpiDefinitionId_VersionNumber",
            schema: "kpi",
            table: "KpiDefinitionVersions",
            columns: new[] { "KpiDefinitionId", "VersionNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_KpiPerformanceRecords_KpiDefinitionId_ReportingPeriodId",
            schema: "kpi",
            table: "KpiPerformanceRecords",
            columns: new[] { "KpiDefinitionId", "ReportingPeriodId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_KpiQuarterlyTargets_KpiDefinitionId_PlanYearLabel",
            schema: "kpi",
            table: "KpiQuarterlyTargets",
            columns: new[] { "KpiDefinitionId", "PlanYearLabel" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationPreferences_EmployeeId_Category",
            schema: "aud",
            table: "NotificationPreferences",
            columns: new[] { "EmployeeId", "Category" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_RecipientEmployeeId_IsRead_CreatedAtUtc",
            schema: "aud",
            table: "Notifications",
            columns: new[] { "RecipientEmployeeId", "IsRead", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationTemplates_TemplateKey_Language_Channel",
            schema: "aud",
            table: "NotificationTemplates",
            columns: new[] { "TemplateKey", "Language", "Channel" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ObjectiveCascadeLinks_ChildObjectiveId",
            schema: "bsc",
            table: "ObjectiveCascadeLinks",
            column: "ChildObjectiveId");

        migrationBuilder.CreateIndex(
            name: "IX_ObjectiveCascadeLinks_ParentObjectiveId_ChildObjectiveId",
            schema: "bsc",
            table: "ObjectiveCascadeLinks",
            columns: new[] { "ParentObjectiveId", "ChildObjectiveId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ObjectiveCascadeLinks_Perspective_ApprovalStatus",
            schema: "bsc",
            table: "ObjectiveCascadeLinks",
            columns: new[] { "Perspective", "ApprovalStatus" });

        migrationBuilder.CreateIndex(
            name: "IX_OrgUnits_Code",
            schema: "org",
            table: "OrgUnits",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OrgUnits_ParentId_HierarchyLevel",
            schema: "org",
            table: "OrgUnits",
            columns: new[] { "ParentId", "HierarchyLevel" });

        migrationBuilder.CreateIndex(
            name: "IX_PerspectiveWeights_StrategyMapId_OrgUnitId_Perspective",
            schema: "bsc",
            table: "PerspectiveWeights",
            columns: new[] { "StrategyMapId", "OrgUnitId", "Perspective" },
            unique: true,
            filter: "[OrgUnitId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_PipProgressReviews_PipPlanId",
            schema: "evl",
            table: "PipProgressReviews",
            column: "PipPlanId");

        migrationBuilder.CreateIndex(
            name: "IX_PlanImportRowLogs_PlanImportBatchId",
            schema: "bsc",
            table: "PlanImportRowLogs",
            column: "PlanImportBatchId");

        migrationBuilder.CreateIndex(
            name: "IX_PlanningCycles_CycleCode",
            schema: "cfg",
            table: "PlanningCycles",
            column: "CycleCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlanVersionSnapshots_PlanningCycleId",
            schema: "bsc",
            table: "PlanVersionSnapshots",
            column: "PlanningCycleId");

        migrationBuilder.CreateIndex(
            name: "IX_RecognitionAwards_EmployeeId",
            schema: "evl",
            table: "RecognitionAwards",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_ReportingPeriods_Code",
            schema: "cfg",
            table: "ReportingPeriods",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RisksAndIssues_ObjectiveId",
            schema: "bsc",
            table: "RisksAndIssues",
            column: "ObjectiveId");

        migrationBuilder.CreateIndex(
            name: "IX_RoleCompetencyProfiles_RoleName_CompetencyCatalogItemId",
            schema: "cfg",
            table: "RoleCompetencyProfiles",
            columns: new[] { "RoleName", "CompetencyCatalogItemId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledReports_ReportTemplateId",
            schema: "rpt",
            table: "ScheduledReports",
            column: "ReportTemplateId");

        migrationBuilder.CreateIndex(
            name: "IX_StrategicObjectives_OrgUnitId_HierarchyLevel_Perspective",
            schema: "bsc",
            table: "StrategicObjectives",
            columns: new[] { "OrgUnitId", "HierarchyLevel", "Perspective" });

        migrationBuilder.CreateIndex(
            name: "IX_StrategicObjectives_StrategyMapId",
            schema: "bsc",
            table: "StrategicObjectives",
            column: "StrategyMapId");

        migrationBuilder.CreateIndex(
            name: "IX_StrategicThemes_StrategyMapId",
            schema: "bsc",
            table: "StrategicThemes",
            column: "StrategyMapId");

        migrationBuilder.CreateIndex(
            name: "IX_StrategyMapCauseLinks_StrategyMapId_FromObjectiveId_ToObjectiveId",
            schema: "bsc",
            table: "StrategyMapCauseLinks",
            columns: new[] { "StrategyMapId", "FromObjectiveId", "ToObjectiveId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StrategyMaps_MapCode",
            schema: "bsc",
            table: "StrategyMaps",
            column: "MapCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SystemApiClients_ApiKeySha256",
            schema: "cfg",
            table: "SystemApiClients",
            column: "ApiKeySha256",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Tenants_HostDomain",
            schema: "cfg",
            table: "Tenants",
            column: "HostDomain",
            unique: true,
            filter: "[HostDomain] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Tenants_TenantCode",
            schema: "cfg",
            table: "Tenants",
            column: "TenantCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserCalendarPreferences_EmployeeId",
            schema: "cfg",
            table: "UserCalendarPreferences",
            column: "EmployeeId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AccessReviews",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "ActingDelegations",
            schema: "org");

        migrationBuilder.DropTable(
            name: "ActionPlanItems",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "ApprovalHistory",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "ApprovalMatrixRules",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "ApprovalTasks",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "AuditLogs",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "Branches",
            schema: "org");

        migrationBuilder.DropTable(
            name: "BranchRegions",
            schema: "org");

        migrationBuilder.DropTable(
            name: "BranchZones",
            schema: "org");

        migrationBuilder.DropTable(
            name: "CalibrationAdjustments",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "CheckInFollowUps",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "CompetencyLevels",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "CompetencyRatings",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "Currencies",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "DiscussionComments",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "DocumentRetentionPolicies",
            schema: "kpi");

        migrationBuilder.DropTable(
            name: "EmployeeBscEligibilities",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "EnterpriseSystemSettings",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "EpdmsRecords",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "EthiopianHolidays",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "EvidenceAccessLogs",
            schema: "kpi");

        migrationBuilder.DropTable(
            name: "EvidenceDocumentVersions",
            schema: "kpi");

        migrationBuilder.DropTable(
            name: "FeatureFlags",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "Feedback360Invitations",
            schema: "fbk");

        migrationBuilder.DropTable(
            name: "HrisSnapshots",
            schema: "org");

        migrationBuilder.DropTable(
            name: "IndividualDevelopmentPlans",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "IntegrationOutbox",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "KpiDefinitionVersions",
            schema: "kpi");

        migrationBuilder.DropTable(
            name: "KpiQuarterlyTargets",
            schema: "kpi");

        migrationBuilder.DropTable(
            name: "MeasurementUnits",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "NotificationPreferences",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "Notifications",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "NotificationTemplates",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "ObjectiveCascadeLinks",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "PerformanceEvaluations",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "PerspectiveWeights",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "PipProgressReviews",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "PlanImportRowLogs",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "PlanVersionSnapshots",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "RatingScaleBands",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "RecognitionAwards",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "RisksAndIssues",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "RoleCompetencyProfiles",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "ScheduledReports",
            schema: "rpt");

        migrationBuilder.DropTable(
            name: "Scorecards",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "SoDRules",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "StandardKpis",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "StandardObjectives",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "StrategicThemes",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "StrategyMapCauseLinks",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "SystemApiClients",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "Tenants",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "UserCalendarPreferences",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "WindowGates",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "Initiatives",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "ApprovalRequests",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "CalibrationSessions",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "EmployeeCheckIns",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "Competencies",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "DiscussionThreads",
            schema: "aud");

        migrationBuilder.DropTable(
            name: "Employees",
            schema: "org");

        migrationBuilder.DropTable(
            name: "OrgUnits",
            schema: "org");

        migrationBuilder.DropTable(
            name: "ReportingPeriods",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "EvidenceDocuments",
            schema: "kpi");

        migrationBuilder.DropTable(
            name: "Feedback360Cycles",
            schema: "fbk");

        migrationBuilder.DropTable(
            name: "PipPlans",
            schema: "evl");

        migrationBuilder.DropTable(
            name: "PlanImportBatches",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "PlanningCycles",
            schema: "cfg");

        migrationBuilder.DropTable(
            name: "ReportTemplates",
            schema: "rpt");

        migrationBuilder.DropTable(
            name: "StrategicObjectives",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "KpiPerformanceRecords",
            schema: "kpi");

        migrationBuilder.DropTable(
            name: "StrategyMaps",
            schema: "bsc");

        migrationBuilder.DropTable(
            name: "KpiDefinitions",
            schema: "kpi");
    }
}
