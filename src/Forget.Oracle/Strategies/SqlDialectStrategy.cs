using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class SqlDialectStrategy : BaseSqlDialectStrategy
    {
        public static SqlDialectStrategy Instance { get; } = new();

        private static readonly string[] _castableTypes = ["CHAR(", "FLOAT(", "INTERVAL ", "NCHAR(", "NUMBER(", "TIMESTAMP("];

        private static readonly HashSet<string> _reservedWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "ACCESS", "ADD", "ALL", "ALTER", "AND", "ANY", "AS", "ASC", "AUDIT", "BETWEEN",
            "BY", "CHAR", "CHECK", "CLUSTER", "COLUMN", "COMMENT", "COMPRESS", "CONNECT", "CREATE", "CURRENT",
            "DATE", "DECIMAL", "DEFAULT", "DELETE", "DESC", "DISTINCT", "DROP", "ELSE", "EXCEPT", "EXCLUSIVE",
            "EXISTS", "FILE", "FLOAT", "FOR", "FROM", "GRANT", "GROUP", "HAVING", "IDENTIFIED", "IMMEDIATE",
            "IN", "INCREMENT", "INDEX", "INITIAL", "INSERT", "INTEGER", "INTERSECT", "INTO", "IS", "LEVEL",
            "LIKE", "LOCK", "LONG", "MAXEXTENTS", "MINUS", "MLSLABEL", "MODE", "MODIFY", "NOAUDIT", "NOCOMPRESS",
            "NOT", "NOWAIT", "NULL", "NUMBER", "OF", "OFFLINE", "ON", "ONLINE", "OPTION", "OR",
            "ORDER", "PCTFREE", "PRIOR", "PUBLIC", "RAW", "RENAME", "RESOURCE", "REVOKE", "ROW", "ROWID",
            "ROWNUM", "ROWS", "SELECT", "SESSION", "SET", "SHARE", "SIZE", "SMALLINT", "START", "SUCCESSFUL",
            "SYNONYM", "SYSDATE", "TABLE", "THEN", "TO", "TRIGGER", "UID", "UNION", "UNIQUE", "UPDATE",
            "USER", "VALIDATE", "VALUES", "VARCHAR", "VARCHAR2", "VIEW", "WHENEVER", "WHERE", "WITH"
        };

        public int MaxInValueCount { get; }
        public override string Terminator { get; } = Environment.NewLine;

        private SqlDialectStrategy()
        {
            MaxInValueCount = 1000;
        }

        public static string RenderCast(string value, string dataType)
        {
            return dataType switch
            {
                "BINARY_DOUBLE" or "BINARY_FLOAT" or "BOOLEAN" or "DATE" or "JSON" or "NUMBER" => $"CAST({value} AS {dataType})",
                "BLOB" or "CLOB" or "NCLOB" or "VECTOR" => $"TO_{dataType}({value})",
                "NVARCHAR2" => $"TO_NCHAR({value})",
                "VARCHAR2" => $"TO_CHAR({value})",
                _ => Array.Exists(_castableTypes, x => dataType.StartsWith(x, StringComparison.Ordinal)) ? $"CAST({value} AS {dataType})" : value
            };
        }

        public override string GetParameterName(string name)
        {
            return name.StartsWith('_') || _reservedWords.Contains(name) ? $"p${name}" : name;
        }

        public override string RenderParameter(string name)
        {
            return $":{name}";
        }

        public override string CastAsString(string sql)
        {
            return $"TO_CHAR({sql})";
        }

        public override GeneratedIdSource GetGeneratedIdSource<TEntity>() where TEntity : class
        {
            if (EntityInfoCache<TEntity>.GeneratedIdSetter is null)
                return GeneratedIdSource.None;

            Type idType = EntityInfoCache<TEntity>.IdProperty.PropertyType;

            return PropertyHelper.IsNumeric(idType) || idType == typeof(string) || idType == typeof(byte[]) ? GeneratedIdSource.OutputParameter : GeneratedIdSource.None;
        }
    }
}
