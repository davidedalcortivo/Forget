using Forget.Core.Caching;
using Forget.Core.Models;


namespace Forget.Tests.Core
{
    /// <summary>
    /// The column cache holds what the database reports for an entity's table. An entity maps the columns it
    /// declares, not necessarily the whole table (audit or legacy columns are common), so the only thing the cache
    /// has to reject is a mapped property whose column is missing.
    /// </summary>
    public class DbColumnInfoCacheTests
    {
        private sealed class PartialEntity
        {
            public int Id { get; set; }
            public int Qty { get; set; }
        }

        private sealed class MissingColumnEntity
        {
            public int Id { get; set; }
            public int Qty { get; set; }
        }

        private static DbColumnInfo Column(string name) => new() { Name = name };

        [Fact]
        public void Add_AcceptsATableWithColumnsTheEntityDoesNotMap()
        {
            Dictionary<string, DbColumnInfo> columns = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Id"] = Column("Id"),
                ["Legacy"] = Column("Legacy"),
                ["Qty"] = Column("Qty"),
                ["Audit"] = Column("Audit")
            };

            DbColumnInfoCache<PartialEntity>.Add("partial", columns);

            Assert.Same(columns, DbColumnInfoCache<PartialEntity>.GetDictValue("partial"));
        }

        [Fact]
        public void Add_RejectsAMappedPropertyWhoseColumnIsMissing()
        {
            Dictionary<string, DbColumnInfo> columns = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Id"] = Column("Id"),
                ["Audit"] = Column("Audit")
            };

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => DbColumnInfoCache<MissingColumnEntity>.Add("missing", columns));

            Assert.Contains(nameof(MissingColumnEntity), ex.Message);
            Assert.Contains("'Qty'", ex.Message);
            Assert.Contains("does not exist", ex.Message);
            Assert.Null(DbColumnInfoCache<MissingColumnEntity>.GetDictValueOrDefault("missing"));
        }
    }
}
