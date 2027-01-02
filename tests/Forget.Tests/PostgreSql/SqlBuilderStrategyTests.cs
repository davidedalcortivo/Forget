namespace Forget.Tests.PostgreSql
{
    /// <summary>
    /// Locks the exact SQL text produced by PostgreSql's <c>SqlBuilderStrategy</c>: <c>LIMIT</c> pagination,
    /// <c>= ANY(...)</c> instead of <c>IN</c> for range filters, <c>ON CONFLICT (...) DO UPDATE SET</c> with the
    /// <c>EXCLUDED</c> pseudo-table for upsert, the source the multi-row writes read their rows from (an <c>unnest</c> or
    /// a list of <c>VALUES</c>), and the <c>::text</c> cast operator for <c>Avg</c> instead of a <c>CAST</c> function call.
    /// <para>
    /// Placeholder positions are filled with distinct marker tokens rather than realistic SQL fragments: these
    /// tests lock where a builder places its placeholders and what literal text surrounds them, not what a real
    /// predicate/value list looks like.
    /// </para>
    /// </summary>
    public class SqlBuilderStrategyTests
    {
        private static readonly Forget.PostgreSql.Strategies.SqlBuilderStrategy _strategy = Forget.PostgreSql.Strategies.SqlBuilderStrategy.Instance;

        private static string Golden(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        [Fact]
        public void GetColumns_ReadsTheTypeOfEachColumnBehindItsDomain()
        {
            string sql = _strategy.GetColumnsSqlBuilder<Widget>().Render("<<SCHEMA>>", "<<TABLE>>");

            Assert.Equal(Golden(
                "WITH RECURSIVE \"columns\" AS (",
                "    SELECT",
                "        \"a\".\"attname\",",
                "        \"a\".\"atttypid\",",
                "        \"a\".\"atttypmod\"",
                "    FROM",
                "        \"pg_attribute\" AS \"a\"",
                "    WHERE",
                "        \"a\".\"attrelid\" = to_regclass(COALESCE(quote_ident(<<SCHEMA>>) || '.', '') || quote_ident(<<TABLE>>))",
                "        AND \"a\".\"attnum\" > 0",
                "        AND NOT \"a\".\"attisdropped\"",
                "    UNION ALL",
                "    SELECT",
                "        \"c\".\"attname\",",
                "        \"t\".\"typbasetype\",",
                "        \"t\".\"typtypmod\"",
                "    FROM",
                "        \"columns\" AS \"c\"",
                "    INNER JOIN",
                "        \"pg_type\" AS \"t\"",
                "    ON",
                "        \"t\".\"oid\" = \"c\".\"atttypid\"",
                "    WHERE",
                "        \"t\".\"typtype\" = 'd'",
                ")",
                "SELECT",
                "    \"c\".\"attname\" AS \"Name\",",
                "    format_type(\"t\".\"oid\", CASE WHEN \"t\".\"typcategory\" IN ('A', 'S', 'V') THEN -1 ELSE \"c\".\"atttypmod\" END) AS \"DataType\",",
                "    \"t\".\"typcategory\" NOT IN ('A', 'C') AS \"IsScalar\"",
                "FROM",
                "    \"columns\" AS \"c\"",
                "INNER JOIN",
                "    \"pg_type\" AS \"t\"",
                "ON",
                "    \"t\".\"oid\" = \"c\".\"atttypid\"",
                "WHERE",
                "    \"t\".\"typtype\" <> 'd';"), sql);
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
                "    \"dbo\".\"Widget\"<<WHERE>>;"), sql);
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
                "    \"dbo\".\"Widget\"<<WHERE>>",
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
                "    \"dbo\".\"Widget\"",
                "WHERE",
                "    \"Id\" = <<ID>>;"), sql);
        }

        [Fact]
        public void Update_SetsColumnsBySchemaQualifiedTable()
        {
            string sql = _strategy.UpdateSqlBuilder<Widget>().Render("<<SET>>");

            Assert.Equal(Golden(
                "UPDATE \"dbo\".\"Widget\"",
                "SET",
                "<<SET>>;"), sql);
        }

        [Fact]
        public void Insert_ListsColumnsThenSingleValuesRow()
        {
            string sql = _strategy.InsertSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"Widget\" (",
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
                "INSERT INTO \"dbo\".\"GeneratedLong\" (",
                "    \"Name\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")",
                "RETURNING \"Number\";"), sql);
        }

        [Fact]
        public void Delete_HasWhereSlotRightAfterTableName()
        {
            string sql = _strategy.DeleteSqlBuilder<Widget>().Render("<<WHERE>>");

            Assert.Equal(Golden("DELETE FROM \"dbo\".\"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Upsert_UsesOnConflictDoUpdateWithExcluded()
        {
            string sql = _strategy.UpsertSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"Widget\" (",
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
                "INSERT INTO \"dbo\".\"UpsertProduct\" (",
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
                "RETURNING \"Id\";"), sql);
        }

        [Fact]
        public void UpsertRange_OnAGeneratedKeyWithoutAValue_IsTheNativeStatement()
        {
            string sql = _strategy.UpsertRangeSqlBuilder<GeneratedIntRow>().Render("<<SOURCE>>");

            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"GeneratedInt\" (",
                "    \"Name\"",
                ")",
                "SELECT",
                "    *",
                "FROM <<SOURCE>> AS \"source\"",
                "ON CONFLICT (\"Id\") DO UPDATE SET",
                "    \"Name\" = EXCLUDED.\"Name\";"), sql);
        }

        [Fact]
        public void UpdateInsert_UpdatesThenInsertsIfTheRowDoesNotExist()
        {
            string sql = _strategy.UpdateInsertSqlBuilder<GeneratedIntRow>().Render("<<SET>>", "<<KEY>>", "<<VALUES>>", "<<KEY>>", "<<SET>>");

            Assert.Equal(Golden(
                "UPDATE \"dbo\".\"GeneratedInt\"",
                "SET",
                "<<SET>>",
                "WHERE",
                "<<KEY>>",
                "RETURNING \"Id\";",
                "",
                "INSERT INTO \"dbo\".\"GeneratedInt\" (",
                "    \"Name\"",
                ")",
                "SELECT",
                "<<VALUES>>",
                "WHERE NOT EXISTS (",
                "    SELECT",
                "        1",
                "    FROM",
                "        \"dbo\".\"GeneratedInt\"",
                "    WHERE",
                "<<KEY>>",
                ")",
                "RETURNING \"Id\";"), sql);
        }

        [Fact]
        public void UpdateInsertRange_UpdatesThenInsertsTheRowsThatDoNotExist()
        {
            string sql = _strategy.UpdateInsertRangeSqlBuilder<GeneratedIntRow>().Render("<<SOURCE>>", "<<SOURCE>>");

            Assert.Equal(Golden(
                "UPDATE \"dbo\".\"GeneratedInt\" AS \"target\"",
                "SET",
                "    \"Name\" = \"source\".\"Name\"",
                "FROM <<SOURCE>> AS \"source\" (\"Id\", \"Name\")",
                "WHERE",
                "    \"target\".\"Id\" = \"source\".\"Id\";",
                "",
                "INSERT INTO \"dbo\".\"GeneratedInt\" (",
                "    \"Name\"",
                ")",
                "SELECT",
                "    \"source\".\"Name\"",
                "FROM <<SOURCE>> AS \"source\" (\"Id\", \"Name\")",
                "WHERE NOT EXISTS (",
                "    SELECT",
                "        1",
                "    FROM",
                "        \"dbo\".\"GeneratedInt\" AS \"target\"",
                "    WHERE",
                "        \"target\".\"Id\" = \"source\".\"Id\"",
                ");"), sql);
        }

        [Fact]
        public void GetByIdRange_FiltersWithEqualsAny()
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
                "    \"dbo\".\"Widget\"",
                "WHERE",
                "    \"Id\" = ANY(<<IDS>>);"), sql);
        }

        [Fact]
        public void UpdateRange_JoinsTheTableWithTheSource()
        {
            string sql = _strategy.UpdateRangeSqlBuilder<Widget>().Render("<<SOURCE>>");

            Assert.Equal(Golden(
                "UPDATE \"dbo\".\"Widget\" AS \"target\"",
                "SET",
                "    \"Name\" = \"source\".\"Name\",",
                "    \"Nickname\" = \"source\".\"Nickname\",",
                "    \"Quantity\" = \"source\".\"Quantity\",",
                "    \"IsActive\" = \"source\".\"IsActive\",",
                "    \"Price\" = \"source\".\"Price\"",
                "FROM <<SOURCE>> AS \"source\" (\"Id\", \"Name\", \"Nickname\", \"Quantity\", \"IsActive\", \"Price\")",
                "WHERE",
                "    \"target\".\"Id\" = \"source\".\"Id\";"), sql);
        }

        [Fact]
        public void InsertRange_InsertsTheRowsOfTheSource()
        {
            string sql = _strategy.InsertRangeSqlBuilder<Widget>().Render("<<SOURCE>>");

            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"Widget\" (",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                ")",
                "SELECT",
                "    *",
                "FROM <<SOURCE>> AS \"source\";"), sql);
        }

        [Fact]
        public void DeleteRange_FiltersWithEqualsAny()
        {
            string sql = _strategy.DeleteRangeSqlBuilder<Widget>().Render("<<IDS>>");

            Assert.Equal(Golden(
                "DELETE FROM \"dbo\".\"Widget\"",
                "WHERE",
                "    \"Id\" = ANY(<<IDS>>);"), sql);
        }

        [Fact]
        public void UpsertRange_UsesOnConflictDoUpdateWithExcluded()
        {
            string sql = _strategy.UpsertRangeSqlBuilder<Widget>().Render("<<SOURCE>>");

            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"Widget\" (",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                ")",
                "SELECT",
                "    *",
                "FROM <<SOURCE>> AS \"source\"",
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
                "            \"dbo\".\"Widget\"<<WHERE>>",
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
                "    \"dbo\".\"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Avg_CastsResultUsingTextOperator()
        {
            string sql = _strategy.AvgSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    AVG(<<COL>>)::text",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Sum_UsesPlainSum()
        {
            string sql = _strategy.SumSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    SUM(<<COL>>)",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Min_UsesPlainMin()
        {
            string sql = _strategy.MinSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    MIN(<<COL>>)",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>;"), sql);
        }

        [Fact]
        public void Max_UsesPlainMax()
        {
            string sql = _strategy.MaxSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    MAX(<<COL>>)",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>;"), sql);
        }
    }
}
