using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommunityComplaints.Migrations
{
    /// <summary>
    /// Inserts the reference data the app cannot work without: the two roles and the departments.
    /// Without these rows, registration fails with "Role not found" on a fresh database,
    /// which is exactly what the integration and UI tests (and the CI pipeline) start from.
    ///
    /// Written as idempotent SQL rather than HasData so that it is safe on databases where
    /// these rows were already added by hand: each row is inserted only if it is missing.
    /// The role IDs are fixed (1 = Staff, 2 = Resident) because the code checks them; see <c>RoleIds</c>.
    /// </summary>
    public partial class SeedReferenceData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                SET IDENTITY_INSERT [Roles] ON;

                IF NOT EXISTS (SELECT 1 FROM [Roles] WHERE [RoleId] = 1 OR [Name] = N'Staff')
                    INSERT INTO [Roles] ([RoleId], [Name]) VALUES (1, N'Staff');

                IF NOT EXISTS (SELECT 1 FROM [Roles] WHERE [RoleId] = 2 OR [Name] = N'Resident')
                    INSERT INTO [Roles] ([RoleId], [Name]) VALUES (2, N'Resident');

                SET IDENTITY_INSERT [Roles] OFF;
                """);

            migrationBuilder.Sql("""
                INSERT INTO [Departments] ([Name])
                SELECT v.[Name]
                FROM (VALUES (N'Maintenance'), (N'Security'), (N'Sanitation'), (N'Utilities')) AS v([Name])
                WHERE NOT EXISTS (SELECT 1 FROM [Departments] d WHERE d.[Name] = v.[Name]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Remove only seeded rows that nothing refers to, so rolling back never breaks real data.
            migrationBuilder.Sql("""
                DELETE FROM [Departments]
                WHERE [Name] IN (N'Maintenance', N'Security', N'Sanitation', N'Utilities')
                  AND NOT EXISTS (SELECT 1 FROM [Complaints] c WHERE c.[DepartmentId] = [Departments].[DepartmentId]);

                DELETE FROM [Roles]
                WHERE [RoleId] IN (1, 2)
                  AND NOT EXISTS (SELECT 1 FROM [Users] u WHERE u.[RoleId] = [Roles].[RoleId]);
                """);
        }
    }
}
