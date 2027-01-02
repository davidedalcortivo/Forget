namespace Forget.Tests.Oracle
{
    /// <summary>
    /// Locks the exact SQL text produced by Oracle's <c>SqlBuilderStrategy</c>: <c>FETCH FIRST ... ROWS ONLY</c>
    /// pagination, <c>MERGE INTO ... USING ... ON (...) WHEN MATCHED/NOT MATCHED</c> for every upsert-shaped
    /// operation (there is no native <c>ON CONFLICT</c>/<c>ON DUPLICATE KEY</c> equivalent), <c>SELECT ... FROM
    /// DUAL</c> wherever a real table isn't otherwise on the FROM clause, <c>TO_CHAR(..., 'TM', 'NLS_NUMERIC_...')</c>
    /// for <c>Avg</c> so the result isn't locale-formatted, no trailing <c>;</c> (Oracle's terminator is just a
    /// newline; a driver-supplied trailing semicolon breaks ODP.NET), and the query
    /// <see cref="GetColumns_ReadsTheTypeOfEachColumnFromTheDictionary"/> locks, which gives <c>UpdateRange</c> and
    /// <c>UpsertRange</c> the type to convert each value to.
    /// <para>
    /// Placeholder positions are filled with distinct marker tokens rather than realistic SQL fragments: these
    /// tests lock where a builder places its placeholders and what literal text surrounds them, not what a real
    /// predicate/value list looks like.
    /// </para>
    /// </summary>
    public class SqlBuilderStrategyTests
    {
        private static readonly Forget.Oracle.Strategies.SqlBuilderStrategy _strategy = Forget.Oracle.Strategies.SqlBuilderStrategy.Instance;

        private static string Golden(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        [Fact]
        public void GetColumns_ReadsTheTypeOfEachColumnFromTheDictionary()
        {
            string sql = _strategy.GetColumnsSqlBuilder<Widget>().Render("<<OWNER>>", "<<TABLE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    \"COLUMN_NAME\" AS \"Name\",",
                "    CASE",
                "        WHEN \"DATA_TYPE\" = 'CHAR' THEN 'CHAR(' || \"CHAR_LENGTH\" || DECODE(\"CHAR_USED\", 'C', ' CHAR', ' BYTE') || ')'",
                "        WHEN \"DATA_TYPE\" = 'FLOAT' THEN 'FLOAT(' || \"DATA_PRECISION\" || ')'",
                "        WHEN \"DATA_TYPE\" = 'NCHAR' THEN 'NCHAR(' || \"CHAR_LENGTH\" || ')'",
                "        WHEN \"DATA_TYPE\" = 'NUMBER' AND \"DATA_SCALE\" IS NOT NULL THEN 'NUMBER(' || NVL(\"DATA_PRECISION\", 38) || ',' || \"DATA_SCALE\" || ')'",
                "        ELSE \"DATA_TYPE\"",
                "    END AS \"DataType\"",
                "FROM",
                "    \"ALL_TAB_COLUMNS\"",
                "WHERE",
                "    \"OWNER\" = NVL(<<OWNER>>, SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA'))",
                "    AND \"TABLE_NAME\" = <<TABLE>>"), sql);
        }

        [Fact]
        public void GetAll_SelectsAllColumnsWithWhereSlotAndNoTrailingSemicolon()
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
                "    \"dbo\".\"Widget\"<<WHERE>>"), sql);
        }

        [Fact]
        public void GetFirst_UsesFetchFirstRowsOnly()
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
                "FETCH FIRST",
                "    <<TAKE>> ROWS ONLY"), sql);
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
                "    \"Id\" = <<ID>>"), sql);
        }

        [Fact]
        public void Update_SetsColumnsBySchemaQualifiedTable()
        {
            string sql = _strategy.UpdateSqlBuilder<Widget>().Render("<<SET>>");

            Assert.Equal(Golden(
                "UPDATE \"dbo\".\"Widget\"",
                "SET",
                "<<SET>>"), sql);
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
                ")"), sql);
        }

        [Fact]
        public void Insert_WithAGeneratedKey_ReturnsItIntoAParameter()
        {
            string sql = _strategy.InsertSqlBuilder<GeneratedIntRow>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"GeneratedInt\" (",
                "    \"Name\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")",
                "RETURNING \"Id\" INTO :p_0"), sql);
        }

        [Fact]
        public void Insert_WithAGeneratedKeyThatCannotBeReadBack_IsAPlainInsert()
        {
            string sql = _strategy.InsertSqlBuilder<GeneratedTokenRow>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"GeneratedInt\" (",
                "    \"Name\"",
                ")",
                "VALUES (",
                "<<VALUES>>",
                ")"), sql);
        }

        [Fact]
        public void Delete_HasWhereSlotRightAfterTableName()
        {
            string sql = _strategy.DeleteSqlBuilder<Widget>().Render("<<WHERE>>");

            Assert.Equal(Golden("DELETE FROM \"dbo\".\"Widget\"<<WHERE>>"), sql);
        }

        [Fact]
        public void Upsert_UsesMergeFromDualWithNullSafeMatch()
        {
            string sql = _strategy.UpsertSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(Golden(
                "MERGE INTO \"dbo\".\"Widget\" \"TARGET\"",
                "USING (",
                "    SELECT",
                "<<VALUES>>",
                "    FROM",
                "        DUAL",
                ") \"SOURCE\"",
                "ON (",
                "    (",
                "        \"TARGET\".\"Id\" = \"SOURCE\".\"Id\"",
                "        OR (\"TARGET\".\"Id\" IS NULL AND \"SOURCE\".\"Id\" IS NULL)",
                "    )",
                ")",
                "WHEN MATCHED THEN",
                "    UPDATE SET",
                "        \"TARGET\".\"Name\" = \"SOURCE\".\"Name\",",
                "        \"TARGET\".\"Nickname\" = \"SOURCE\".\"Nickname\",",
                "        \"TARGET\".\"Quantity\" = \"SOURCE\".\"Quantity\",",
                "        \"TARGET\".\"IsActive\" = \"SOURCE\".\"IsActive\",",
                "        \"TARGET\".\"Price\" = \"SOURCE\".\"Price\"",
                "WHEN NOT MATCHED THEN",
                "    INSERT (",
                "        \"Id\",",
                "        \"Name\",",
                "        \"Nickname\",",
                "        \"Quantity\",",
                "        \"IsActive\",",
                "        \"Price\"",
                "    )",
                "    VALUES (",
                "        \"SOURCE\".\"Id\",",
                "        \"SOURCE\".\"Name\",",
                "        \"SOURCE\".\"Nickname\",",
                "        \"SOURCE\".\"Quantity\",",
                "        \"SOURCE\".\"IsActive\",",
                "        \"SOURCE\".\"Price\"",
                "    )"), sql);
        }

        [Fact]
        public void Upsert_WithAGeneratedKey_UpdatesOrInsertsInABlockThatReturnsTheIdAndTheRows()
        {
            string sql = _strategy.UpsertSqlBuilder<UpsertProduct>().Render("<<SET>>", "<<KEY>>", "<<VALUES>>");

            Assert.Equal(Golden(
                "BEGIN",
                "    UPDATE \"dbo\".\"UpsertProduct\"",
                "    SET",
                "<<SET>>",
                "    WHERE",
                "<<KEY>>",
                "    RETURNING MAX(\"Id\") INTO :p_0;",
                "    :p_1 := SQL%ROWCOUNT;",
                "",
                "    IF SQL%ROWCOUNT = 0 THEN",
                "        INSERT INTO \"dbo\".\"UpsertProduct\" (",
                "            \"Sku\",",
                "            \"Name\",",
                "            \"Stock\"",
                "        )",
                "        VALUES (",
                "<<VALUES>>",
                "        )",
                "        RETURNING \"Id\" INTO :p_0;",
                "        :p_1 := SQL%ROWCOUNT;",
                "    END IF;",
                "END;"), sql);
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
                "    \"dbo\".\"Widget\"",
                "WHERE",
                "    \"Id\" IN <<IDS>>"), sql);
        }

        [Fact]
        public void UpdateRange_IsTheUpdateOfOneRow()
        {
            string sql = _strategy.UpdateRangeSqlBuilder<Widget>().Render("<<SET>>");

            Assert.Equal(_strategy.UpdateSqlBuilder<Widget>().Render("<<SET>>"), sql);
        }

        [Fact]
        public void InsertRange_IsTheInsertOfOneRow()
        {
            // The rows travel as arrays, one per column, and Oracle runs the statement once for each of them.
            string sql = _strategy.InsertRangeSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(_strategy.InsertSqlBuilder<Widget>().Render("<<VALUES>>"), sql);
        }

        [Fact]
        public void InsertRange_WithAGeneratedKey_ReturnsItOnlyWhenAsked()
        {
            string sql = _strategy.InsertRangeSqlBuilder<UpsertProduct>().Render("<<VALUES>>");

            Assert.DoesNotContain("RETURNING", sql);
            Assert.Equal(_strategy.InsertSqlBuilder<UpsertProduct>().Render("<<VALUES>>"), _strategy.GeneratedIdInsertSqlBuilder<UpsertProduct>().Render("<<VALUES>>"));
            Assert.Equal(sql.TrimEnd() + Environment.NewLine + "RETURNING \"Id\" INTO :p_0" + Environment.NewLine, _strategy.GeneratedIdInsertSqlBuilder<UpsertProduct>().Render("<<VALUES>>"));
        }

        [Fact]
        public void DeleteRange_FiltersWithIn()
        {
            string sql = _strategy.DeleteRangeSqlBuilder<Widget>().Render("<<IDS>>");

            Assert.Equal(Golden(
                "DELETE FROM \"dbo\".\"Widget\"",
                "WHERE",
                "    \"Id\" IN <<IDS>>"), sql);
        }

        [Fact]
        public void UpsertRange_IsTheMergeOfOneRow_EvenWithAGeneratedKey()
        {
            string sql = _strategy.UpsertRangeSqlBuilder<Widget>().Render("<<VALUES>>");

            Assert.Equal(_strategy.UpsertSqlBuilder<Widget>().Render("<<VALUES>>"), sql);
            Assert.StartsWith("MERGE INTO \"dbo\".\"UpsertProduct\"", _strategy.UpsertRangeSqlBuilder<UpsertProduct>().Render("<<VALUES>>"));
        }

        [Fact]
        public void Exists_SelectsCaseFromDual()
        {
            string sql = _strategy.ExistsSqlBuilder<Widget>().Render("<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    CASE",
                "        WHEN EXISTS (",
                "            SELECT",
                "                1",
                "            FROM",
                "                \"dbo\".\"Widget\"<<WHERE>>",
                "        )",
                "        THEN",
                "            1",
                "        ELSE",
                "            0",
                "    END",
                "FROM",
                "    DUAL"), sql);
        }

        [Fact]
        public void Count_UsesPlainCount()
        {
            string sql = _strategy.CountSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    COUNT(<<COL>>)",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>"), sql);
        }

        [Fact]
        public void Avg_FormatsResultAsInvariantDecimalString()
        {
            string sql = _strategy.AvgSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    TO_CHAR(",
                "        AVG(<<COL>>),",
                "        'TM',",
                "        'NLS_NUMERIC_CHARACTERS=''.,'''",
                "    )",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>"), sql);
        }

        [Fact]
        public void Sum_UsesPlainSum()
        {
            string sql = _strategy.SumSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    SUM(<<COL>>)",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>"), sql);
        }

        [Fact]
        public void Min_UsesPlainMin()
        {
            string sql = _strategy.MinSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    MIN(<<COL>>)",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>"), sql);
        }

        [Fact]
        public void Max_UsesPlainMax()
        {
            string sql = _strategy.MaxSqlBuilder<Widget>().Render("<<COL>>", "<<WHERE>>");

            Assert.Equal(Golden(
                "SELECT",
                "    MAX(<<COL>>)",
                "FROM",
                "    \"dbo\".\"Widget\"<<WHERE>>"), sql);
        }
    }
}
