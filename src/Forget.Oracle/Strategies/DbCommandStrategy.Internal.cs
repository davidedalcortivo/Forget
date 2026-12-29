using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using Forget.Oracle.Utilities;
using Oracle.ManagedDataAccess.Client;
using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class DbCommandStrategy : BaseDbCommandStrategy<SqlBuilderStrategy>
    {
        private static readonly HashSet<Type> _textPropertyTypes = [typeof(byte[]), typeof(char), typeof(char?), typeof(string)];

        private DbColumnInfo[] GetColumns<TEntity>(DbConnection connection, IReadOnlyList<PropertyInfo> properties) where TEntity : class
        {
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            IDictionary<string, DbColumnInfo> columns = DbColumnInfoCache<TEntity>.GetDictValue(SqlDialectStrategy.GetConnectionId(connection));

            return [.. properties.Select(x => columns[columnNamesByPropertyName[x.Name]])];
        }

        private static bool IsText(PropertyInfo property, DbColumnInfo column)
        {
            return _textPropertyTypes.Contains(property.PropertyType) && column.DataType!.Contains("CHAR", StringComparison.Ordinal);
        }

        private string RenderCastParameter(PropertyInfo property, DbColumnInfo column)
        {
            string parameter = SqlDialectStrategy.RenderParameter(SqlDialectStrategy.GetParameterName(property.Name));
            return IsText(property, column) ? parameter : Strategies.SqlDialectStrategy.RenderCast(parameter, column.DataType!);
        }

        private static Action<IDbCommand, IDbDataParameter[][]> CreateArrayBinder(IReadOnlyList<PropertyInfo> properties, DbColumnInfo[] columns, bool useLobs)
        {
            OracleDbType?[] fixedLengthTypes = [.. columns.Select((x, i) => x.DataType switch
            {
                string dataType when IsText(properties[i], x) && dataType.StartsWith("CHAR(", StringComparison.Ordinal) => OracleDbType.Char,
                string dataType when IsText(properties[i], x) && dataType.StartsWith("NCHAR(", StringComparison.Ordinal) => OracleDbType.NChar,
                _ => (OracleDbType?)null
            })];

            return (command, arrays) => OracleCommandHelper.BindArrays(command, arrays, fixedLengthTypes, useLobs);
        }

        private void AddGeneratedIdParameter<TEntity>(DynamicParameters parameters) where TEntity : class
        {
            AddGeneratedIdParameter(parameters, SqlTranslationContext.GeneratedIdParameterName, EntityInfoCache<TEntity>.IdProperty.PropertyType);
        }

        protected override DynamicParameters CreateRangeParameters()
        {
            return new IndexedDynamicParameters(x =>
            {
                OracleCommandHelper.AlignParameters(x);
                OracleCommandHelper.BindByPosition(x);
            });
        }

        protected override void RenderGeneratedIdUpsertSql<TEntity>(StringBuilder sqlBuffer, DynamicParameters parameters, TEntity entity, int row) where TEntity : class
        {
            string idParameterName = $"{SqlTranslationContext.GeneratedIdParameterName}_{row}";
            string idParameter = SqlDialectStrategy.RenderParameter(idParameterName);

            if (row == 0)
                parameters.Add(SqlTranslationContext.AffectedRowsParameterName, null, DbType.Int32, ParameterDirection.Output);

            AddGeneratedIdParameter(parameters, idParameterName, EntityInfoCache<TEntity>.IdProperty.PropertyType);
            (StringBuilder updateBuffer, StringBuilder updateKeyBuffer, StringBuilder insertBuffer, _) = RenderUpdateInsertParameters(parameters, entity, $"_{row}", "        ", "            ");

            SqlBuilderCache<TEntity, SqlBuilderStrategy>.GeneratedIdUpsertSql.RenderTo(sqlBuffer, updateBuffer, updateKeyBuffer, idParameter, insertBuffer, idParameter);
        }
    }
}
