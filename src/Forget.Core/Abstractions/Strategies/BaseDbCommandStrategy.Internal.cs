using Dapper;
using Forget.Core.Abstractions.Models;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections;
using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;


namespace Forget.Core.Abstractions.Strategies
{
    internal abstract partial class BaseDbCommandStrategy<TStrategy> : IDbCommandStrategy where TStrategy : ISqlBuilderStrategy
    {
        protected virtual void EnsureIdType<TEntity>(PropertyInfo idProperty, object? id) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(id);
            PropertyHelper.EnsureValueType<TEntity>(idProperty, id.GetType());
        }

        protected virtual void EnsureIdType<TEntity, TKey>(PropertyInfo idProperty, TKey id) where TEntity : class where TKey : notnull
        {
            if (!typeof(TKey).IsValueType)
                ArgumentNullException.ThrowIfNull(id);

            PropertyHelper.EnsureValueType<TEntity>(idProperty, typeof(TKey));
        }

        protected virtual List<object> ToIdList<TEntity>(PropertyInfo idProperty, IEnumerable ids) where TEntity : class
        {
            List<object> idList = ids is ICollection collection ? new(collection.Count) : [];
            Type? idType = null;

            foreach (object? id in ids)
            {
                EnsureIdType<TEntity>(idProperty, id);

                Type _idType = id.GetType();
                idType ??= _idType;

                if (_idType != idType)
                    throw new ArgumentException($"All the ids must have the same type, but '{idType}' and '{_idType}' were both provided for the entity '{typeof(TEntity).Name}'.");

                idList.Add(id);
            }

            return idList;
        }

        protected virtual DbColumnInfo[] GetColumns<TEntity>(DbConnection connection, IReadOnlyList<PropertyInfo> properties) where TEntity : class
        {
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            IDictionary<string, DbColumnInfo> columns = DbColumnInfoCache<TEntity>.GetDictValue(SqlDialectStrategy.GetConnectionId(connection));

            return [.. properties.Select(x => columns[columnNamesByPropertyName[x.Name]])];
        }

        protected virtual (TEntity[], TEntity[]) SplitByGeneratedUpsertKey<TEntity>(TEntity[] entities) where TEntity : class
        {
            if (EntityInfoCache<TEntity>.GeneratedUpsertKeyProperties.Length == 0)
                return ([], entities);

            ILookup<bool, TEntity> entitiesByHasKey = entities.ToLookup(PropertyHelper.HasGeneratedUpsertKey);

            return ([.. entitiesByHasKey[true]], [.. entitiesByHasKey[false]]);
        }

        protected virtual void EnsureGeneratedId<TEntity>() where TEntity : class
        {
            PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;

            if (EntityInfoCache<TEntity>.GeneratedIdSetter is null)
                throw new InvalidOperationException($"The keys of the entity '{typeof(TEntity).Name}' can't be populated: the property '{idProperty.Name}' must be marked with [DatabaseGenerated] and have a setter.");

            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.None)
                throw new InvalidOperationException($"The keys of the entity '{typeof(TEntity).Name}' can't be populated: this database can't return the property '{idProperty.Name}' of type '{idProperty.PropertyType}'.");
        }

        protected virtual StringBuilder RenderInsertParameters<TEntity>(DynamicParameters parameters, TEntity entity, string parameterSuffix, string indentation) where TEntity : class
        {
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;

            StringBuilder sqlBuffer = new();

            for (int i = 0; i < insertProperties.Length; i++)
            {
                string propertyName = insertProperties[i].Name;
                string parameterName = SqlDialectStrategy.GetParameterName($"{propertyName}{parameterSuffix}");
                object? parameterValue = propertyGettersByPropertyName[propertyName](entity);

                sqlBuffer.Append(indentation);
                sqlBuffer.AppendAndBindParameter(SqlDialectStrategy, parameters, parameterName, parameterValue, insertProperties[i].PropertyType);
                sqlBuffer.AppendSeparator(i, insertProperties.Length, false);
            }

            return sqlBuffer;
        }

        protected virtual (StringBuilder, StringBuilder, StringBuilder, StringBuilder) RenderUpdateInsertParameters<TEntity>(DynamicParameters parameters, TEntity entity, string parameterSuffix, string updateIndentation, string insertIndentation) where TEntity : class
        {
            ImmutableArray<PropertyInfo> upsertProperties = EntityInfoCache<TEntity>.UpsertProperties;
            ImmutableArray<PropertyInfo> upsertKeyProperties = EntityInfoCache<TEntity>.UpsertKeyProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;

            StringBuilder updateBuffer = new();
            StringBuilder updateKeyBuffer = new();
            StringBuilder insertKeyBuffer = new();

            for (int i = 0; i < upsertProperties.Length; i++)
            {
                string propertyName = upsertProperties[i].Name;
                string parameterName = SqlDialectStrategy.GetParameterName($"{propertyName}{parameterSuffix}");
                object? parameterValue = propertyGettersByPropertyName[propertyName](entity);

                updateBuffer.Append(updateIndentation);
                updateBuffer.Append(SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[propertyName]));
                updateBuffer.Append(" = ");
                updateBuffer.AppendAndBindParameter(SqlDialectStrategy, parameters, parameterName, parameterValue, upsertProperties[i].PropertyType);
                updateBuffer.AppendSeparator(i, upsertProperties.Length, false);
            }

            StringBuilder insertBuffer = RenderInsertParameters(parameters, entity, parameterSuffix, insertIndentation);

            for (int i = 0; i < upsertKeyProperties.Length; i++)
            {
                string propertyName = upsertKeyProperties[i].Name;
                string parameterName = SqlDialectStrategy.GetParameterName($"{propertyName}{parameterSuffix}");
                object? parameterValue = propertyGettersByPropertyName[propertyName](entity);

                string column = SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[propertyName]);
                string parameter = SqlDialectStrategy.RenderParameter(parameterName);

                updateKeyBuffer.AppendNullSafeEquals(SqlDialectStrategy, column, parameter, i, updateIndentation);
                insertKeyBuffer.AppendNullSafeEquals(SqlDialectStrategy, column, parameter, i, "        ");
                parameters.Add(parameterName, parameterValue, SqlDialectStrategy.GetDbType(upsertKeyProperties[i].PropertyType, parameterValue));
            }

            return (updateBuffer, updateKeyBuffer, insertBuffer, insertKeyBuffer);
        }

        protected virtual void RenderUpdateInsertSql<TEntity>(StringBuilder sqlBuffer, SqlTemplate sqlTemplate, DynamicParameters parameters, TEntity entity, string parameterSuffix, string updateIndentation, string insertIndentation) where TEntity : class
        {
            (StringBuilder updateBuffer, StringBuilder updateKeyBuffer, StringBuilder insertBuffer, StringBuilder insertKeyBuffer) = RenderUpdateInsertParameters(parameters, entity, parameterSuffix, updateIndentation, insertIndentation);
            sqlTemplate.RenderTo(sqlBuffer, updateBuffer, updateKeyBuffer, insertBuffer, insertKeyBuffer, updateBuffer);
        }

        protected virtual void RenderUpsertSql<TEntity>(StringBuilder sqlBuffer, DynamicParameters parameters, TEntity entity, string parameterSuffix) where TEntity : class
        {
            if (PropertyHelper.HasGeneratedUpsertKey(entity))
                RenderUpdateInsertSql(sqlBuffer, SqlBuilderCache<TEntity, TStrategy>.UpdateInsertSql, parameters, entity, parameterSuffix, "    ", "    ");
            else
                SqlBuilderCache<TEntity, TStrategy>.UpsertSql.RenderTo(sqlBuffer, RenderInsertParameters(parameters, entity, parameterSuffix, "    "));
        }

        protected virtual void RenderGeneratedIdUpsertSql<TEntity>(StringBuilder sqlBuffer, DynamicParameters parameters, TEntity entity, int row) where TEntity : class
        {
            RenderUpsertSql(sqlBuffer, parameters, entity, $"_{row}");
        }

        protected virtual List<DbCommandInfo> BuildGeneratedIdInsertRangeCommands<TEntity>(IEnumerable<TEntity> entities, int batchSize, string parameterIndentation) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);
            EnsureGeneratedId<TEntity>();

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];
            Type idType = EntityInfoCache<TEntity>.IdProperty.PropertyType;
            SqlTemplate insertSql = SqlBuilderCache<TEntity, TStrategy>.GeneratedIdInsertSql;
            SqlTemplate insertRangeSql = SqlBuilderCache<TEntity, TStrategy>.GeneratedIdInsertRangeSql;
            bool useOutputParameter = SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.OutputParameter;

            return BuildRangeCommands(entityArray.Length, batchSize, 0, (batchBuffer, batchStart, start, end, parameters) =>
            {
                StringBuilder sqlBuffer = new();

                for (int j = start; j < end; j++)
                {
                    string parameterSuffix = $"_{j - batchStart}";
                    string idParameterName = $"{SqlTranslationContext.GeneratedIdParameterName}{parameterSuffix}";

                    insertSql.RenderTo(sqlBuffer, RenderInsertParameters(parameters, entityArray[j], parameterSuffix, parameterIndentation), SqlDialectStrategy.RenderParameter(idParameterName));

                    if (useOutputParameter)
                        AddGeneratedIdParameter(parameters, idParameterName, idType);

                    if (j < end - 1)
                        sqlBuffer.AppendLine();
                }

                insertRangeSql.RenderTo(batchBuffer, sqlBuffer);
            }, string.Empty, string.Empty);
        }

        protected virtual List<DbCommandInfo> BuildGeneratedIdUpsertRangeCommands<TEntity>(IEnumerable<TEntity> entities, int batchSize) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);
            EnsureGeneratedId<TEntity>();

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];
            SqlTemplate upsertRangeSql = SqlBuilderCache<TEntity, TStrategy>.GeneratedIdUpsertRangeSql;

            return BuildRangeCommands(entityArray.Length, batchSize, 0, (batchBuffer, batchStart, start, end, parameters) =>
            {
                StringBuilder sqlBuffer = new();

                for (int j = start; j < end; j++)
                {
                    RenderGeneratedIdUpsertSql(sqlBuffer, parameters, entityArray[j], j - batchStart);

                    if (j < end - 1)
                        sqlBuffer.AppendLine();
                }

                upsertRangeSql.RenderTo(batchBuffer, sqlBuffer);
            }, string.Empty, string.Empty);
        }

        protected virtual void AddGeneratedIdParameter(DynamicParameters parameters, string parameterName, Type idType)
        {
            (DbType dbType, int? size) = idType switch
            {
                Type type when type == typeof(string) => (DbType.String, 4000),
                Type type when type == typeof(byte[]) => (DbType.Binary, 2000),
                _ => (DbType.Decimal, (int?)null)
            };

            parameters.Add(parameterName, null, dbType, ParameterDirection.Output, size);
        }

        protected virtual (string?, DynamicParameters?) Translate<TEntity>(Expression<Func<TEntity, bool>>? predicate, DynamicParameters? parameters) where TEntity : class
        {
            string? clause = null;

            if (predicate is not null)
                (clause, parameters) = ExpressionTranslator<TEntity>.Translate(SqlDialectStrategy, predicate, parameters);

            return (clause, parameters);
        }

        protected virtual (string?, DynamicParameters?) Translate<TEntity>(IFilterNode<TEntity>? filterNode, DynamicParameters? parameters) where TEntity : class
        {
            string? clause = null;

            if (filterNode is not null)
                (clause, parameters) = FilterNodeTranslator<TEntity>.Translate(SqlDialectStrategy, filterNode, parameters);

            return (clause, parameters);
        }

        protected virtual DbCommandInfo BuildGetFirstCommand<TEntity>(string? clause, DynamicParameters? parameters, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, int take) where TEntity : class
        {
            StringBuilder sqlBuffer = new();
            parameters ??= new();

            sqlBuffer.AppendWhereClause(clause, string.Empty);
            sqlBuffer.AppendSort(SqlDialectStrategy, sortDescriptors, true);

            string takeName = "Take";
            parameters.Add(takeName, take);

            string sql = SqlBuilderCache<TEntity, TStrategy>.GetFirstSql.Render(sqlBuffer, SqlDialectStrategy.RenderParameter(takeName));
            return new(sql, parameters);
        }

        protected virtual DbCommandInfo BuildGetByIdCommand<TEntity>(PropertyInfo idProperty, object id) where TEntity : class
        {
            DynamicParameters parameters = new();
            string idParameterName = SqlDialectStrategy.GetParameterName(idProperty.Name);

            string sql = SqlBuilderCache<TEntity, TStrategy>.GetByIdSql.Render(SqlDialectStrategy.RenderParameter(idParameterName));
            parameters.Add(idParameterName, id);
            return new(sql, parameters);
        }

        protected virtual DbCommandInfo BuildGetPageCommand<TEntity>(string? clause, DynamicParameters? parameters, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, int? skip, int? take) where TEntity : class
        {
            bool useSkip = skip is not null && skip >= 0;
            bool useTake = take is not null && take >= 0;

            if (!useSkip && useTake)
                return BuildGetFirstCommand(clause, parameters, sortDescriptors, take!.Value);

            StringBuilder sqlBuffer = new();
            sqlBuffer.AppendWhereClause(clause, string.Empty);

            if (useSkip)
            {
                string skipName = "Skip";
                string takeName = "Take";

                sqlBuffer.AppendSort(SqlDialectStrategy, sortDescriptors, true);
                sqlBuffer.Append(SqlDialectStrategy.Pagination(SqlDialectStrategy.RenderParameter(skipName), SqlDialectStrategy.RenderParameter(takeName)));

                parameters ??= new();
                parameters.Add(skipName, skip);

                if (useTake)
                    parameters.Add(takeName, take);
                else
                    parameters.Add(takeName, long.MaxValue);
            }
            else
            {
                sqlBuffer.AppendSort(SqlDialectStrategy, sortDescriptors, false);
            }

            string sql = SqlBuilderCache<TEntity, TStrategy>.GetAllSql.Render(sqlBuffer);
            return new(sql, parameters);
        }

        protected virtual DbCommandInfo BuildUpdateCommand<TEntity>(TEntity entity, DynamicParameters parameters) where TEntity : class
        {
            PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;
            ImmutableArray<PropertyInfo> updateProperties = EntityInfoCache<TEntity>.UpdateProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;

            string idParameterName = SqlDialectStrategy.GetParameterName(idProperty.Name);

            string clause = $"{SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[idProperty.Name])} = {SqlDialectStrategy.RenderParameter(idParameterName)}";
            parameters.Add(idParameterName, propertyGettersByPropertyName[idProperty.Name](entity));

            return BuildUpdateCommand<TEntity>(updateProperties, x => propertyGettersByPropertyName[x](entity), clause, parameters);
        }

        protected virtual DbCommandInfo BuildUpdateCommand<TEntity>(IReadOnlyList<PropertyInfo> properties, Func<string, object?> propertyGetter, string? clause, DynamicParameters? parameters) where TEntity : class
        {
            ImmutableDictionary<string, PropertyInfo> propertiesByPropertyName = EntityInfoCache<TEntity>.PropertiesByPropertyName;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            StringBuilder sqlBuffer = new();
            parameters ??= new();

            for (int i = 0; i < properties.Count; i++)
            {
                string propertyName = properties[i].Name;
                string parameterName = SqlDialectStrategy.GetParameterName(propertyName);
                object? parameterValue = propertyGetter(propertyName);

                sqlBuffer.Append("    ");
                sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[propertyName]));
                sqlBuffer.Append(" = ");
                sqlBuffer.AppendAndBindParameter(SqlDialectStrategy, parameters, parameterName, parameterValue, propertiesByPropertyName[propertyName].PropertyType);
                sqlBuffer.AppendSeparator(i, properties.Count, false);
            }

            sqlBuffer.AppendWhereClause(clause, string.Empty);

            string sql = SqlBuilderCache<TEntity, TStrategy>.UpdateSql.Render(sqlBuffer);
            return new(sql, parameters);
        }

        protected virtual DbCommandInfo BuildDeleteCommand<TEntity>(string? clause, DynamicParameters? parameters) where TEntity : class
        {
            StringBuilder sqlBuffer = new();
            sqlBuffer.AppendWhereClause(clause, string.Empty);

            string sql = SqlBuilderCache<TEntity, TStrategy>.DeleteSql.Render(sqlBuffer);
            return new(sql, parameters);
        }

        protected virtual DbCommandInfo BuildDeleteCommand<TEntity>(PropertyInfo idProperty, object? id) where TEntity : class
        {
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            DynamicParameters parameters = new();
            string idParameterName = SqlDialectStrategy.GetParameterName(idProperty.Name);

            string clause = $"{SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[idProperty.Name])} = {SqlDialectStrategy.RenderParameter(idParameterName)}";
            parameters.Add(idParameterName, id);

            return BuildDeleteCommand<TEntity>(clause, parameters);
        }

        protected virtual List<DbCommandInfo> BuildInRangeCommands(SqlTemplate sqlTemplate, IReadOnlyList<object> idList, int batchSize, int chunkSize, PropertyInfo idProperty, bool useUnion)
        {
            return BuildInRangeCommands(sqlTemplate, idList.Count, (start, end) => ParameterHelper.CreateArray(idList, start, end), batchSize, chunkSize, idProperty, useUnion);
        }

        protected virtual DynamicParameters CreateRangeParameters()
        {
            return new();
        }

        protected virtual List<DbCommandInfo> BuildRangeCommands(int count, int batchSize, int chunkSize, Action<StringBuilder, int, int, int, DynamicParameters> renderChunk, string chunkSeparator, string batchTerminator)
        {
            if (count == 0)
                return [];

            if (batchSize <= 0)
                batchSize = count;

            List<DbCommandInfo> commands = new((count + batchSize - 1) / batchSize);
            StringBuilder batchBuffer = new();
            DynamicParameters parameters = CreateRangeParameters();
            string sql = string.Empty;
            int _batchSize = batchSize;
            int s = 0;

            for (int i = 0; i < count; i += _batchSize)
            {
                if (chunkSize > 0 && chunkSize < batchSize)
                    _batchSize = Math.Min(chunkSize, batchSize - s);

                int end = Math.Min(i + _batchSize, count);

                renderChunk(batchBuffer, i - s, i, end, parameters);
                s += end - i;

                if (s >= batchSize || end >= count)
                {
                    batchBuffer.Append(batchTerminator);

                    if (!batchBuffer.Equals(sql))
                        sql = batchBuffer.ToString();

                    commands.Add(new(sql, parameters) { RowCount = s });
                    batchBuffer.Clear();
                    parameters = CreateRangeParameters();
                    s = 0;
                }
                else
                {
                    batchBuffer.Append(chunkSeparator);
                }
            }

            return commands;
        }

        protected virtual bool HaveSameParameterType(Type propertyType, object left, object right)
        {
            return (propertyType != typeof(object) && !propertyType.IsAbstract) || left.GetType() == right.GetType();
        }

        protected virtual int CountRowsOfSameType(Type propertyType, object?[] values)
        {
            object? first = null;
            int count = 0;

            foreach (object? value in values)
            {
                if (value is not null)
                {
                    first ??= value;

                    if (!HaveSameParameterType(propertyType, first, value))
                        return count;
                }

                count++;
            }

            return count;
        }

        protected virtual List<DbCommandInfo> BuildArrayRangeCommands<TEntity>(string sql, TEntity[] entities, IReadOnlyList<PropertyInfo> properties, int batchSize, Action<IDbCommand, IDbDataParameter[][]> bindArrays, Action<DynamicParameters>? addOutputParameters) where TEntity : class
        {
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;
            string[] parameterNames = [.. properties.Select(x => SqlDialectStrategy.GetParameterName(x.Name))];

            if (batchSize <= 0)
                batchSize = entities.Length;

            List<DbCommandInfo> commands = [];
            int start = 0;

            while (start < entities.Length)
            {
                object?[][] columns = new object?[properties.Count][];
                int rowCount = Math.Min(batchSize, entities.Length - start);

                for (int i = 0; i < columns.Length; i++)
                {
                    Func<TEntity, object?> propertyGetter = propertyGettersByPropertyName[properties[i].Name];
                    object?[] values = new object?[rowCount];

                    for (int j = 0; j < rowCount; j++)
                        values[j] = propertyGetter(entities[start + j]);

                    columns[i] = values;
                    rowCount = CountRowsOfSameType(properties[i].PropertyType, values);
                }

                for (int i = 0; i < columns.Length; i++)
                    Array.Resize(ref columns[i], rowCount);

                ArrayDynamicParameters parameters = new(parameterNames, columns, rowCount, bindArrays);
                addOutputParameters?.Invoke(parameters);

                commands.Add(new(sql, parameters) { RowCount = rowCount });
                start += rowCount;
            }

            return commands;
        }

        protected virtual List<DbCommandInfo> BuildInRangeCommands(SqlTemplate sqlTemplate, int idCount, Func<int, int, Array> createIdArray, int batchSize, int chunkSize, PropertyInfo idProperty, bool useUnion)
        {
            string chunkSeparator = useUnion ? $"{Environment.NewLine}UNION ALL{Environment.NewLine}" : $"{SqlDialectStrategy.Terminator}{Environment.NewLine}";
            int j = 0;

            return BuildRangeCommands(idCount, batchSize, chunkSize, (batchBuffer, batchStart, start, end, parameters) =>
            {
                if (start == batchStart)
                    j = 0;

                string parameterName = SqlDialectStrategy.GetParameterName($"{idProperty.Name}Array_{j}_");
                parameters.Add(parameterName, createIdArray(start, end));
                j++;

                sqlTemplate.RenderToWithoutLastTerminator(batchBuffer, SqlDialectStrategy.RenderParameter(parameterName));
            }, chunkSeparator, SqlDialectStrategy.Terminator);
        }

        protected virtual List<DbCommandInfo> BuildInRangeCommands<TEntity, TKey>(SqlTemplate sqlTemplate, IEnumerable<TKey> ids, int batchSize, int chunkSize, bool useUnion) where TEntity : class where TKey : notnull
        {
            PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;
            PropertyHelper.EnsureValueType<TEntity>(idProperty, typeof(TKey));

            TKey[] idArray = [.. ids];

            if (!typeof(TKey).IsValueType)
            {
                foreach (TKey id in idArray)
                    ArgumentNullException.ThrowIfNull(id);
            }

            if (idArray is byte[] byteIdArray)
            {
                short[] shortIdArray = Array.ConvertAll(byteIdArray, x => (short)x);
                return BuildInRangeCommands(sqlTemplate, shortIdArray.Length, (start, end) => start == 0 && end == shortIdArray.Length ? shortIdArray : shortIdArray[start..end], batchSize, chunkSize, idProperty, useUnion);
            }

            return BuildInRangeCommands(sqlTemplate, idArray.Length, (start, end) => start == 0 && end == idArray.Length ? idArray : idArray[start..end], batchSize, chunkSize, idProperty, useUnion);
        }

        protected virtual DbCommandInfo BuildExistsCommand<TEntity>(string? clause, DynamicParameters? parameters) where TEntity : class
        {
            StringBuilder sqlBuffer = new();
            sqlBuffer.AppendWhereClause(clause, "            ");

            string sql = SqlBuilderCache<TEntity, TStrategy>.ExistsSql.Render(sqlBuffer);
            return new(sql, parameters);
        }

        protected virtual DbCommandInfo BuildAggregateCommand<TEntity>(SqlTemplate sqlTemplate, PropertyInfo? property, string? clause, DynamicParameters? parameters) where TEntity : class
        {
            string column;

            if (property is null)
            {
                column = "*";
            }
            else
            {
                ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
                column = SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[property.Name]);
            }

            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendWhereClause(clause, string.Empty);

            string sql = sqlTemplate.Render(column, sqlBuffer);
            return new(sql, parameters);
        }

        protected virtual DbCommandInfo BuildSumOrAvgCommand<TEntity>(DbConnection connection, SqlTemplate sqlTemplate, PropertyInfo property, string? clause, DynamicParameters? parameters) where TEntity : class
        {
            return BuildAggregateCommand<TEntity>(sqlTemplate, property, clause, parameters);
        }
    }
}
