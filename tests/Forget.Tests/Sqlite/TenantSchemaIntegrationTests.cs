using Forget.Sqlite.Extensions;
using Microsoft.Data.Sqlite;


namespace Forget.Tests.Sqlite
{
    /// <summary>
    /// An entity without a schema in <c>[Table]</c> is left unqualified, so SQLite resolves it in the
    /// file of the connection, as it resolves hand-written SQL: one entity works with a file per tenant.
    /// </summary>
    [Collection(SqliteCollection.Name)]
    public class TenantSchemaIntegrationTests
    {
        private readonly SqliteFixture _fixture;

        public TenantSchemaIntegrationTests(SqliteFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        [Fact]
        public async Task AnEntityWithoutASchema_IsReadFromTheFileOfTheConnection()
        {
            await using SqliteConnection tenantA = new(_fixture.ConnectionStringFor("tenant_a"));
            await using SqliteConnection tenantB = new(_fixture.ConnectionStringFor("tenant_b"));

            Assert.Equal("tenant_a", (await tenantA.GetByIdAsync<TenantRow>(1, cancellationToken: Ct))!.Name);
            Assert.Equal("tenant_b", (await tenantB.GetByIdAsync<TenantRow>(1, cancellationToken: Ct))!.Name);
        }

        [Fact]
        public async Task UpdateRangeAsync_OnTenantsWhoseColumnsAreInADifferentOrder_WritesEachValueInItsColumn()
        {
            await using SqliteConnection tenantA = new(_fixture.ConnectionStringFor("tenant_a"));
            await using SqliteConnection tenantB = new(_fixture.ConnectionStringFor("tenant_b"));

            await tenantA.UpdateRangeAsync([new TenantRow { Id = 2, Name = "updated a", Amount = 11 }], cancellationToken: Ct);
            await tenantB.UpdateRangeAsync([new TenantRow { Id = 2, Name = "updated b", Amount = 21 }], cancellationToken: Ct);

            TenantRow a = (await tenantA.GetByIdAsync<TenantRow>(2, cancellationToken: Ct))!;
            TenantRow b = (await tenantB.GetByIdAsync<TenantRow>(2, cancellationToken: Ct))!;
            Assert.Equal(("updated a", 11), (a.Name, a.Amount));
            Assert.Equal(("updated b", 21), (b.Name, b.Amount));
        }
    }
}
