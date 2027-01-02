using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Text;


namespace Forget.Sqlite.Strategies
{
    internal sealed partial class SqlBuilderStrategy : BaseSqlBuilderStrategy<SqlDialectStrategy>
    {
        private string BuildReturningSql<TEntity>() where TEntity : class
        {
            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.None)
                return string.Empty;

            string idColumn = RenderIdColumn<TEntity>();

            return $"{Environment.NewLine}RETURNING {idColumn} AS {idColumn}";
        }

        private SqlTemplate BuildUpsertSql<TEntity>(string output) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, EntityInfoCache<TEntity>.InsertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.AppendLine("VALUES (");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine(")");
            sqlBuffer.Append("ON CONFLICT (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, EntityInfoCache<TEntity>.UpsertKeyProperties, null, string.Empty, false, true);
            sqlBuffer.Append(") DO UPDATE SET");
            sqlBuffer.AppendSetColumns<TEntity>(SqlDialectStrategy, EntityInfoCache<TEntity>.UpsertProperties, "EXCLUDED", null, "    ");
            sqlBuffer.Append(output);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }
    }
}
