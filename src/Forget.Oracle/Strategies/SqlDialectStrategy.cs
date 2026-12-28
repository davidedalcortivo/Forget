using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class SqlDialectStrategy : BaseSqlDialectStrategy
    {
        public static SqlDialectStrategy Instance { get; } = new();

        public int MaxInValueCount { get; }
        
        private SqlDialectStrategy()
        {
            MaxInValueCount = 1000;
        }

        public override string Terminator { get; } = Environment.NewLine;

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
