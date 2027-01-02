using Forget.Core.Abstractions.Strategies;
using Forget.Core.Models;


namespace Forget.Core.Caching
{
    internal static class SqlBuilderCache<TEntity, TStrategy> where TEntity : class where TStrategy : ISqlBuilderStrategy
    {
        private static volatile bool _isInitialized = false;
        private static readonly object _lock = new();

        public static SqlTemplate GetColumnsSql { get; private set; } = null!;
        public static SqlTemplate GetAllSql { get; private set; } = null!;
        public static SqlTemplate GetFirstSql { get; private set; } = null!;
        public static SqlTemplate GetByIdSql { get; private set; } = null!;
        public static SqlTemplate UpdateSql { get; private set; } = null!;
        public static SqlTemplate InsertSql { get; private set; } = null!;
        public static SqlTemplate DeleteSql { get; private set; } = null!;
        public static SqlTemplate UpsertSql { get; private set; } = null!;
        public static SqlTemplate UpdateInsertSql { get; private set; } = null!;
        public static SqlTemplate GetByIdRangeSql { get; private set; } = null!;
        public static SqlTemplate UpdateRangeSql { get; private set; } = null!;
        public static SqlTemplate InsertRangeSql { get; private set; } = null!;
        public static SqlTemplate DeleteRangeSql { get; private set; } = null!;
        public static SqlTemplate UpsertRangeSql { get; private set; } = null!;
        public static SqlTemplate UpdateInsertRangeSql { get; private set; } = null!;
        public static SqlTemplate GeneratedIdInsertSql { get; private set; } = null!;
        public static SqlTemplate GeneratedIdInsertRangeSql { get; private set; } = null!;
        public static SqlTemplate GeneratedIdUpsertSql { get; private set; } = null!;
        public static SqlTemplate GeneratedIdUpsertRangeSql { get; private set; } = null!;
        public static SqlTemplate ExistsSql { get; private set; } = null!;
        public static SqlTemplate CountSql { get; private set; } = null!;
        public static SqlTemplate AvgSql { get; private set; } = null!;
        public static SqlTemplate SumSql { get; private set; } = null!;
        public static SqlTemplate MinSql { get; private set; } = null!;
        public static SqlTemplate MaxSql { get; private set; } = null!;

        public static void Initialize(TStrategy strategy)
        {
            if (!_isInitialized)
            {
                lock (_lock)
                {
                    if (!_isInitialized)
                    {
                        GetColumnsSql = strategy.GetColumnsSqlBuilder<TEntity>();
                        GetAllSql = strategy.GetAllSqlBuilder<TEntity>();
                        GetFirstSql = strategy.GetFirstSqlBuilder<TEntity>();
                        GetByIdSql = strategy.GetByIdSqlBuilder<TEntity>();
                        UpdateSql = strategy.UpdateSqlBuilder<TEntity>();
                        InsertSql = strategy.InsertSqlBuilder<TEntity>();
                        DeleteSql = strategy.DeleteSqlBuilder<TEntity>();
                        UpsertSql = strategy.UpsertSqlBuilder<TEntity>();
                        UpdateInsertSql = strategy.UpdateInsertSqlBuilder<TEntity>();
                        GetByIdRangeSql = strategy.GetByIdRangeSqlBuilder<TEntity>();
                        UpdateRangeSql = strategy.UpdateRangeSqlBuilder<TEntity>();
                        InsertRangeSql = strategy.InsertRangeSqlBuilder<TEntity>();
                        DeleteRangeSql = strategy.DeleteRangeSqlBuilder<TEntity>();
                        UpsertRangeSql = strategy.UpsertRangeSqlBuilder<TEntity>();
                        UpdateInsertRangeSql = strategy.UpdateInsertRangeSqlBuilder<TEntity>();
                        GeneratedIdInsertSql = strategy.GeneratedIdInsertSqlBuilder<TEntity>();
                        GeneratedIdInsertRangeSql = strategy.GeneratedIdInsertRangeSqlBuilder<TEntity>();
                        GeneratedIdUpsertSql = strategy.GeneratedIdUpsertSqlBuilder<TEntity>();
                        GeneratedIdUpsertRangeSql = strategy.GeneratedIdUpsertRangeSqlBuilder<TEntity>();
                        ExistsSql = strategy.ExistsSqlBuilder<TEntity>();
                        CountSql = strategy.CountSqlBuilder<TEntity>();
                        AvgSql = strategy.AvgSqlBuilder<TEntity>();
                        SumSql = strategy.SumSqlBuilder<TEntity>();
                        MinSql = strategy.MinSqlBuilder<TEntity>();
                        MaxSql = strategy.MaxSqlBuilder<TEntity>();

                        _isInitialized = true;
                    }
                }
            }
        }
    }
}
