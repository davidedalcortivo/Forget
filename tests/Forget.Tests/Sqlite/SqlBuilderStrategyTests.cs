namespace Forget.Tests.Sqlite
{
    /// <summary>
    /// Locks the exact SQL text produced by SQLite's <c>SqlBuilderStrategy</c>: <c>LIMIT</c> pagination,
    /// <c>ON CONFLICT (...) DO UPDATE SET</c> with the <c>EXCLUDED</c> pseudo-table for upsert, the alias of the returned key,
    /// and the multi-row writes, which have the statement of one row. Unlike PostgreSql's, the columns of a table are never
    /// read (<see cref="GetColumns_IsNotImplemented"/>).
    /// <para>
    /// Placeholder positions are filled with distinct marker tokens rather than realistic SQL fragments: these
    /// tests lock where a builder places its placeholders and what literal text surrounds them, not what a real
    /// predicate/value list looks like.
    /// </para>
    /// </summary>
    public class SqlBuilderStrategyTests
    {
        private static readonly Forget.Sqlite.Strategies.SqlBuilderStrategy _strategy = Forget.Sqlite.Strategies.SqlBuilderStrategy.Instance;

        private static string Golden(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        [Fact]
        public void GetColumns_IsNotImplemented()
        {
            string sql = _strategy.GetColumnsSqlBuilder<Widget>().Render();

            Assert.Equal(string.Empty, sql);
        }

        [Fact]
        public void GetAll_SelectsAllColumnsWithWhereSlot()
        {
            string sql = _strategy.GetAllSqlBuilder<Widget>().Render("<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                "FROM",
                "    \"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void GetFirst_UsesLimitAfterWhereSlot()
        {
            string sql = _strategy.GetFirstSqlBuilder<Widget>().Render("<<WHERE>>", "<<TAKE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                "FROM",
                "    \"Widget\"<<WHERE>>",
                "LIMIT",
                "    <<TAKE>>;"), sql);
        }

        [Fact]
        public void GetById_FiltersOnIdentifierColumn()
        {
            string sql = _strategy.GetByIdSqlBuilder<Widget>().Render("<<ID>>");

            Assert.Equal(Golden(
                "SELECT",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                "FROM",
                "    \"Widget\"",
                "WHERE",
                "    \"Id\" = <<ID>>;"), sql);
        }

        [Fact]
        public void Update_SetsColumns()
        {
            string sql = _strategy.UpdateSqlBuilder<Widget>().Render("<<SET>>");

            Assert.Equal(Golden(
                "UPDATE \"Widget\"",
                "SET",
                "<<SET>>;"), sql);
        }

        [Fact]
        public void Insert_ListsColumnsThenSingleValuesRow()
        {
            string sql = _strategy.InsertSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"Widget\" (",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ");"), sql);
        }

        [Fact]
        public void Insert_WithAGeneratedKey_ReturnsItsColumn()
        {
            string sql = _strategy.InsertSqlBuilder<GeneratedLongRow>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"GeneratedLong\" (",
                "    \"Name\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")",
                "RETURNING \"Number\" AS \"Number\";"), sql);
        }

        [Fact]
        public void Delete_HasWhereSlotRightAfterTableName()
        {
            string sql = _strategy.DeleteSqlBuilder<Widget>().Render("<<WHERE>>");

            Assert.Equal(Golden("DELETE FROM \"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Upsert_UsesOnConflictDoUpdateWithExcluded()
        {
            string sql = _strategy.UpsertSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"Widget\" (",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")",
                "ON CONFLICT (\"Id\") DO UPDATE SET",
                "    \"Name\" = EXCLUDED.\"Name\",",
                "    \"Nickname\" = EXCLUDED.\"Nickname\",",
                "    \"Quantity\" = EXCLUDED.\"Quantity\",",
                "    \"IsActive\" = EXCLUDED.\"IsActive\",",
                "    \"Price\" = EXCLUDED.\"Price\";"), sql);
        }

        [Fact]
        public void Upsert_WithAGeneratedKey_ReturnsItsColumn()
        {
            string sql = _strategy.UpsertSqlBuilder<UpsertProduct>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"UpsertProduct\" (",
                "    \"Sku\",",
                "    \"Name\",",
                "    \"Stock\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")",
                "ON CONFLICT (\"Sku\") DO UPDATE SET",
                "    \"Name\" = EXCLUDED.\"Name\",",
                "    \"Stock\" = EXCLUDED.\"Stock\"",
                "RETURNING \"Id\" AS \"Id\";"), sql);
        }

        [Fact]
        public void UpsertRange_OnAGeneratedKeyWithoutAValue_IsTheNativeStatement()
        {
            string sql = _strategy.UpsertRangeSqlBuilder<GeneratedIntRow>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"GeneratedInt\" (",
                "    \"Name\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")",
                "ON CONFLICT (\"Id\") DO UPDATE SET",
                "    \"Name\" = EXCLUDED.\"Name\";"), sql);
        }

        [Fact]
        public void UpdateInsert_UpdatesThenInsertsIfTheRowDoesNotExist()
        {
            string sql = _strategy.UpdateInsertSqlBuilder<GeneratedIntRow>().Render("<<SET>>", "<<KEY>>", "<<VALUES>>", "<<KEY>>", "<<SET>>");

            Assert.Equal(Golden(
                "UPDATE \"GeneratedInt\"",
                "SET",
                "<<SET>>",
                "WHERE",
                "<<KEY>>",
                "RETURNING \"Id\" AS \"Id\";",
                "",
                "INSERT INTO \"GeneratedInt\" (",
                "    \"Name\"",
                ")",
                "SELECT",
                "<<VALUES>>",
                "WHERE NOT EXISTS (",
                "    SELECT",
                "        1",
                "    FROM",
                "        \"GeneratedInt\"",
                "    WHERE",
                "<<KEY>>",
                ")",
                "RETURNING \"Id\" AS \"Id\";"), sql);
        }

        [Fact]
        public void UpdateInsertRange_IsTheSameWithoutReturningTheKey()
        {
            string sql = _strategy.UpdateInsertRangeSqlBuilder<GeneratedIntRow>().Render("<<SET>>", "<<KEY>>", "<<VALUES>>", "<<KEY>>", "<<SET>>");
            string expected = _strategy.UpdateInsertSqlBuilder<GeneratedIntRow>().Render("<<SET>>", "<<KEY>>", "<<VALUES>>", "<<KEY>>", "<<SET>>");

            Assert.Equal(expected.Replace($"{Environment.NewLine}RETURNING \"Id\" AS \"Id\"", string.Empty), sql);
        }

        [Fact]
        public void GetByIdRange_FiltersWithIn()
        {
            string sql = _strategy.GetByIdRangeSqlBuilder<Widget>().Render("<<IDS>>");

            Assert.Equal(Golden(
                "SELECT",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                "FROM",
                "    \"Widget\"",
                "WHERE",
                "    \"Id\" IN <<IDS>>;"), sql);
        }

        [Fact]
        public void UpdateRange_IsTheUpdateOfOneRow()
        {
            string sql = _strategy.UpdateRangeSqlBuilder<Widget>().Render("<<SET>>");

            Assert.Equal(Golden(
                "UPDATE \"Widget\"",
                "SET",
                "<<SET>>;"), sql);
        }

        [Fact]
        public void InsertRange_InsertsOneRow()
        {
            string sql = _strategy.InsertRangeSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"Widget\" (",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ");"), sql);
        }

        [Fact]
        public void DeleteRange_FiltersWithIn()
        {
            string sql = _strategy.DeleteRangeSqlBuilder<Widget>().Render("<<IDS>>");

            Assert.Equal(Golden(
                "DELETE FROM \"Widget\"",
                "WHERE",
                "    \"Id\" IN <<IDS>>;"), sql);
        }

        [Fact]
        public void UpsertRange_UsesOnConflictDoUpdateWithExcluded()
        {
            string sql = _strategy.UpsertRangeSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"Widget\" (",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")",
                "ON CONFLICT (\"Id\") DO UPDATE SET",
                "    \"Name\" = EXCLUDED.\"Name\",",
                "    \"Nickname\" = EXCLUDED.\"Nickname\",",
                "    \"Quantity\" = EXCLUDED.\"Quantity\",",
                "    \"IsActive\" = EXCLUDED.\"IsActive\",",
                "    \"Price\" = EXCLUDED.\"Price\";"), sql);
        }

        [Fact]
        public void Exists_UsesPlainExistsWithNoCast()
        {
            string sql = _strategy.ExistsSqlBuilder<Widget>().Render("<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    EXISTS (",
                "        SELECT",
                "            1",
                "        FROM",
                "            \"Widget\"<<WHERE>>",
                "    );"), sql);
        }

        [Fact]
        public void Count_UsesPlainCount()
        {
            string sql = _strategy.CountSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    COUNT(<<COL>>)",
                "FROM",
                "    \"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Avg_CastsTheResultAsText()
        {
            string sql = _strategy.AvgSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    CAST(AVG(<<COL>>) AS TEXT)",
                "FROM",
                "    \"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Sum_UsesPlainSum()
        {
            string sql = _strategy.SumSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    SUM(<<COL>>)",
                "FROM",
                "    \"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Min_UsesPlainMin()
        {
            string sql = _strategy.MinSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    MIN(<<COL>>)",
                "FROM",
                "    \"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Max_UsesPlainMax()
        {
            string sql = _strategy.MaxSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    MAX(<<COL>>)",
                "FROM",
                "    \"Widget\"<<WHERE>>;"), sql);
        }
    }
}
