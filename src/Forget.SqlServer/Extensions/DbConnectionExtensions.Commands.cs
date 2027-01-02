using Forget.Core.Abstractions.Models;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.SqlServer.Strategies;
using Microsoft.Data.SqlClient;
using System.Collections;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq.Expressions;
using System.Reflection;


namespace Forget.SqlServer.Extensions
{
    public static partial class DbConnectionExtensions
    {
        /// <summary>
        /// Ensures the cached SQL commands for <typeparamref name="TEntity"/> are initialized.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to initialize the cache for.</typeparam>
        /// <param name="connection">The connection the commands are for. The cached SQL does not depend on it: a table without a
        /// schema is left unqualified and resolved by each connection's session.</param>
        /// <remarks>
        /// Every other extension method in this class calls this method automatically before doing its own work, so
        /// calling it directly is only useful to pay the one-time initialization cost ahead of time (for example,
        /// during application startup) rather than on the first real call.
        /// <para>
        /// This is distinct from <c>LoadDbCache</c>/<c>LoadDbCacheAsync</c>, which additionally reads
        /// metadata from the database. Only <see cref="AvgCommand{TEntity}(SqlConnection, Expression{Func{TEntity, decimal?}})"/>
        /// and <see cref="SumCommand{TEntity}(SqlConnection, Expression{Func{TEntity, decimal?}})"/> (and their
        /// overloads) require that metadata to have already been loaded; the other commands in this class do not.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static void LoadRuntimeCache<TEntity>(this SqlConnection connection) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
        }

        /// <summary>
        /// Builds the command that retrieves every <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, no
        /// explicit ordering is applied.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo GetAllCommand<TEntity>(this SqlConnection connection, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetAllCommand(connection, (IFilterNode<TEntity>?)null, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves every <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the returned rows must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, no
        /// explicit ordering is applied.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo GetAllCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetAllCommand(connection, predicate, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves every <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the returned rows must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, no
        /// explicit ordering is applied.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo GetAllCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetAllCommand(connection, filterNode, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves the first <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, the
        /// results are ordered by the identifier property instead, to ensure a deterministic result.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// This overload and the corresponding <c>GetFirstOrDefaultCommand</c> overload generate the same SQL; the
        /// difference between requiring a match and allowing none only matters when the command is executed.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo GetFirstCommand<TEntity>(this SqlConnection connection, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetFirstCommand(connection, (IFilterNode<TEntity>?)null, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves the first <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, the
        /// results are ordered by the identifier property instead, to ensure a deterministic result.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// This overload and the corresponding <c>GetFirstOrDefaultCommand</c> overload generate the same SQL; the
        /// difference between requiring a match and allowing none only matters when the command is executed.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo GetFirstCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetFirstCommand(connection, predicate, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves the first <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, the
        /// results are ordered by the identifier property instead, to ensure a deterministic result.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// This overload and the corresponding <c>GetFirstOrDefaultCommand</c> overload generate the same SQL; the
        /// difference between requiring a match and allowing none only matters when the command is executed.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo GetFirstCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetFirstCommand(connection, filterNode, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves the first <typeparamref name="TEntity"/> row, or none.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, the
        /// results are ordered by the identifier property instead, to ensure a deterministic result.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// This overload and the corresponding <c>GetFirstCommand</c> overload generate the same SQL; the difference
        /// between requiring a match and allowing none only matters when the command is executed.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo GetFirstOrDefaultCommand<TEntity>(this SqlConnection connection, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetFirstOrDefaultCommand(connection, (IFilterNode<TEntity>?)null, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves the first <typeparamref name="TEntity"/> row matching the specified
        /// predicate, or none.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, the
        /// results are ordered by the identifier property instead, to ensure a deterministic result.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// This overload and the corresponding <c>GetFirstCommand</c> overload generate the same SQL; the difference
        /// between requiring a match and allowing none only matters when the command is executed.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo GetFirstOrDefaultCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetFirstOrDefaultCommand(connection, predicate, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves the first <typeparamref name="TEntity"/> row matching the specified
        /// filter, or none.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty, the
        /// results are ordered by the identifier property instead, to ensure a deterministic result.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// This overload and the corresponding <c>GetFirstCommand</c> overload generate the same SQL; the difference
        /// between requiring a match and allowing none only matters when the command is executed.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo GetFirstOrDefaultCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetFirstOrDefaultCommand(connection, filterNode, sortDescriptors);
        }

        /// <summary>
        /// Builds the command that retrieves the single <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command does not limit the number of returned rows at the SQL level; enforcing that
        /// exactly one row is returned is the responsibility of whichever code executes the command (for example,
        /// Dapper's <c>QuerySingle</c>).
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo GetSingleCommand<TEntity>(this SqlConnection connection) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetSingleCommand(connection, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that retrieves the single <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command does not limit the number of returned rows at the SQL level; enforcing that
        /// exactly one row is returned is the responsibility of whichever code executes the command (for example,
        /// Dapper's <c>QuerySingle</c>).
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo GetSingleCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetSingleCommand(connection, predicate);
        }

        /// <summary>
        /// Builds the command that retrieves the single <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command does not limit the number of returned rows at the SQL level; enforcing that
        /// exactly one row is returned is the responsibility of whichever code executes the command (for example,
        /// Dapper's <c>QuerySingle</c>).
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo GetSingleCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetSingleCommand(connection, filterNode);
        }

        /// <summary>
        /// Builds the command that retrieves the single <typeparamref name="TEntity"/> row, or none.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command does not limit the number of returned rows at the SQL level; enforcing that at
        /// most one row is returned is the responsibility of whichever code executes the command (for example,
        /// Dapper's <c>QuerySingleOrDefault</c>).
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo GetSingleOrDefaultCommand<TEntity>(this SqlConnection connection) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetSingleOrDefaultCommand(connection, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that retrieves the single <typeparamref name="TEntity"/> row matching the specified
        /// predicate, or none.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command does not limit the number of returned rows at the SQL level; enforcing that at
        /// most one row is returned is the responsibility of whichever code executes the command (for example,
        /// Dapper's <c>QuerySingleOrDefault</c>).
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo GetSingleOrDefaultCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetSingleOrDefaultCommand(connection, predicate);
        }

        /// <summary>
        /// Builds the command that retrieves the single <typeparamref name="TEntity"/> row matching the specified
        /// filter, or none.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the returned row must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command does not limit the number of returned rows at the SQL level; enforcing that at
        /// most one row is returned is the responsibility of whichever code executes the command (for example,
        /// Dapper's <c>QuerySingleOrDefault</c>).
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo GetSingleOrDefaultCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetSingleOrDefaultCommand(connection, filterNode);
        }

        /// <summary>
        /// Builds the command that retrieves the <typeparamref name="TEntity"/> row with the specified identifier.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="id">
        /// The identifier of the row to retrieve. Its type must be compatible with the type of
        /// <typeparamref name="TEntity"/>'s identifier property (for instance the same type,
        /// or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="id"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The type of <paramref name="id"/> is not compatible with the type of <typeparamref name="TEntity"/>'s identifier
        /// property.
        /// </exception>
        public static DbCommandInfo GetByIdCommand<TEntity>(this SqlConnection connection, object id) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetByIdCommand<TEntity>(connection, id);
        }

        /// <summary>
        /// Builds the command that retrieves the <typeparamref name="TEntity"/> row with the specified identifier, when it is
        /// held as a <typeparamref name="TKey"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TKey">
        /// The type of the identifier, which must be compatible with the type of <typeparamref name="TEntity"/>'s identifier
        /// property (for instance the same type, or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="id">The identifier of the row to retrieve.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// It builds the same command as the overload that takes an untyped identifier, and refuses the same identifiers. The type
        /// of the identifier is checked against <typeparamref name="TKey"/> instead of being read from the value, so prefer it when
        /// the identifier is already typed.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="id"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <typeparamref name="TKey"/> is not compatible with the type of <typeparamref name="TEntity"/>'s identifier property.
        /// </exception>
        public static DbCommandInfo GetByIdCommand<TEntity, TKey>(this SqlConnection connection, TKey id) where TEntity : class where TKey : notnull
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetByIdCommand<TEntity, TKey>(connection, id);
        }

        /// <summary>
        /// Builds the command that retrieves a page of <typeparamref name="TEntity"/> rows.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty and
        /// <paramref name="skip"/> or <paramref name="take"/> is specified, the results are ordered by the
        /// identifier property instead, to ensure stable pagination.
        /// </param>
        /// <param name="skip">The number of matching rows to skip. When <see langword="null"/> or negative, no rows are skipped.</param>
        /// <param name="take">
        /// The maximum number of rows to return. When <see langword="null"/> or negative, every row is returned,
        /// starting after <paramref name="skip"/> if specified.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// When <paramref name="skip"/> is <see langword="null"/> or negative and <paramref name="take"/> is
        /// specified, this generates the same command as the corresponding <c>GetFirstCommand</c> overload, using
        /// <paramref name="take"/> in place of a fixed limit of one row.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo GetPageCommand<TEntity>(this SqlConnection connection, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null, int? skip = null, int? take = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetPageCommand(connection, (IFilterNode<TEntity>?)null, sortDescriptors, skip, take);
        }

        /// <summary>
        /// Builds the command that retrieves a page of <typeparamref name="TEntity"/> rows matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the returned rows must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty and
        /// <paramref name="skip"/> or <paramref name="take"/> is specified, the results are ordered by the
        /// identifier property instead, to ensure stable pagination.
        /// </param>
        /// <param name="skip">The number of matching rows to skip. When <see langword="null"/> or negative, no rows are skipped.</param>
        /// <param name="take">
        /// The maximum number of rows to return. When <see langword="null"/> or negative, every row is returned,
        /// starting after <paramref name="skip"/> if specified.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// When <paramref name="skip"/> is <see langword="null"/> or negative and <paramref name="take"/> is
        /// specified, this generates the same command as the corresponding <c>GetFirstCommand</c> overload, using
        /// <paramref name="take"/> in place of a fixed limit of one row.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo GetPageCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null, int? skip = null, int? take = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetPageCommand(connection, predicate, sortDescriptors, skip, take);
        }

        /// <summary>
        /// Builds the command that retrieves a page of <typeparamref name="TEntity"/> rows matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the returned rows must satisfy. When <see langword="null"/>, no filter is applied.
        /// </param>
        /// <param name="sortDescriptors">
        /// The properties to sort the results by, in order of precedence. When <see langword="null"/> or empty and
        /// <paramref name="skip"/> or <paramref name="take"/> is specified, the results are ordered by the
        /// identifier property instead, to ensure stable pagination.
        /// </param>
        /// <param name="skip">The number of matching rows to skip. When <see langword="null"/> or negative, no rows are skipped.</param>
        /// <param name="take">
        /// The maximum number of rows to return. When <see langword="null"/> or negative, every row is returned,
        /// starting after <paramref name="skip"/> if specified.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// When <paramref name="skip"/> is <see langword="null"/> or negative and <paramref name="take"/> is
        /// specified, this generates the same command as the corresponding <c>GetFirstCommand</c> overload, using
        /// <paramref name="take"/> in place of a fixed limit of one row.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo GetPageCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors = null, int? skip = null, int? take = null) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.GetPageCommand(connection, filterNode, sortDescriptors, skip, take);
        }

        /// <summary>
        /// Builds the command that updates every column of <paramref name="entity"/>'s row, except its identifier,
        /// any database-generated property, and any property marked <see cref="NotMappedAttribute"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to update.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="entity">The entity whose current property values are written back to its row.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the update.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entity"/> is <see langword="null"/>.
        /// </exception>
        public static DbCommandInfo UpdateCommand<TEntity>(this SqlConnection connection, TEntity entity) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.UpdateCommand(connection, entity);
        }

        /// <summary>
        /// Builds the command that updates the specified columns for every <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to update.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="values">
        /// An object whose public properties specify the columns to update and their new values. A property that is
        /// the identifier (either one named "Id", case-insensitive, or the property marked with
        /// <see cref="KeyAttribute"/>), or is marked as database-generated or <see cref="NotMappedAttribute"/>,
        /// is silently ignored rather than treated as a column to update.
        /// Every other property must correspond to an updatable property of <typeparamref name="TEntity"/>,
        /// and its type must fit that property's type: the same type, or a narrower numeric one (an <c>int</c> for a
        /// <c>long</c> property, for instance).
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the update.</returns>
        /// <remarks>
        /// The generated command has no <c>WHERE</c> clause and updates every row in the table. Use one of the
        /// overloads that also accepts a predicate or a filter to restrict which rows are updated.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="values"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="values"/> has no properties left to update once its identifier, database-generated, and
        /// <see cref="NotMappedAttribute"/>-marked properties are excluded; or one of its remaining properties
        /// does not correspond to an updatable property of <typeparamref name="TEntity"/>, or
        /// a remaining property's type does not fit the corresponding property's type.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// More than one property of <paramref name="values"/> is marked with <see cref="KeyAttribute"/>, or
        /// one of its property names is reserved for internal use by this library.
        /// </exception>
        public static DbCommandInfo UpdateCommand<TEntity>(this SqlConnection connection, object values) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.UpdateCommand(connection, values, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that updates the specified columns for every <typeparamref name="TEntity"/> row
        /// matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to update.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="values">
        /// An object whose public properties specify the columns to update and their new values. A property that is
        /// the identifier (either one named "Id", case-insensitive, or the property marked with
        /// <see cref="KeyAttribute"/>), or is marked as database-generated or <see cref="NotMappedAttribute"/>,
        /// is silently ignored rather than treated as a column to update.
        /// Every other property must correspond to an updatable property of <typeparamref name="TEntity"/>,
        /// and its type must fit that property's type: the same type, or a narrower numeric one (an <c>int</c> for a
        /// <c>long</c> property, for instance).
        /// </param>
        /// <param name="predicate">
        /// An optional predicate the updated rows must satisfy. When <see langword="null"/>, every row is updated.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the update.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="values"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="values"/> has no properties left to update once its identifier, database-generated, and
        /// <see cref="NotMappedAttribute"/>-marked properties are excluded; or one of its remaining properties
        /// does not correspond to an updatable property of <typeparamref name="TEntity"/>, or
        /// a remaining property's type does not fit the corresponding property's type.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// More than one property of <paramref name="values"/> is marked with <see cref="KeyAttribute"/>, or
        /// one of its property names is reserved for internal use by this library.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo UpdateCommand<TEntity>(this SqlConnection connection, object values, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.UpdateCommand(connection, values, predicate);
        }

        /// <summary>
        /// Builds the command that updates the specified columns for every <typeparamref name="TEntity"/> row
        /// matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to update.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="values">
        /// An object whose public properties specify the columns to update and their new values. A property that is
        /// the identifier (either one named "Id", case-insensitive, or the property marked with
        /// <see cref="KeyAttribute"/>), or is marked as database-generated or <see cref="NotMappedAttribute"/>,
        /// is silently ignored rather than treated as a column to update.
        /// Every other property must correspond to an updatable property of <typeparamref name="TEntity"/>,
        /// and its type must fit that property's type: the same type, or a narrower numeric one (an <c>int</c> for a
        /// <c>long</c> property, for instance).
        /// </param>
        /// <param name="filterNode">
        /// An optional filter the updated rows must satisfy. When <see langword="null"/>, every row is updated.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the update.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="values"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="values"/> has no properties left to update once its identifier, database-generated, and
        /// <see cref="NotMappedAttribute"/>-marked properties are excluded; or one of its remaining properties
        /// does not correspond to an updatable property of <typeparamref name="TEntity"/>, or
        /// a remaining property's type does not fit the corresponding property's type.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// More than one property of <paramref name="values"/> is marked with <see cref="KeyAttribute"/>, or
        /// one of its property names is reserved for internal use by this library.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo UpdateCommand<TEntity>(this SqlConnection connection, object values, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.UpdateCommand(connection, values, filterNode);
        }

        /// <summary>
        /// Builds the command that inserts <paramref name="entity"/> as a new row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to insert.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="entity">The entity to insert.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the insert.</returns>
        /// <remarks>
        /// Every property that is not marked <see cref="NotMappedAttribute"/> or as database-generated
        /// is included in the generated <c>INSERT</c>, including the identifier property
        /// unless it is itself database-generated.
        /// <para>
        /// When the identifier property is marked as database-generated and has a setter, the command also reads back the
        /// value the database generates.
        /// A numeric identifier is read back only if it is an <c>IDENTITY</c> column: if it comes from a sequence, the row
        /// is inserted and the entity keeps the value it had. Reading back an identifier that is not a number requires
        /// the permission to read the table, not only to insert into it.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entity"/> is <see langword="null"/>.
        /// </exception>
        public static DbCommandInfo InsertCommand<TEntity>(this SqlConnection connection, TEntity entity) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.InsertCommand(connection, entity);
        }

        /// <summary>
        /// Builds the command that deletes <paramref name="entity"/>'s row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="entity">The entity whose row is deleted, matched by its identifier.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the delete.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entity"/> is <see langword="null"/>.
        /// </exception>
        public static DbCommandInfo DeleteCommand<TEntity>(this SqlConnection connection, TEntity entity) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.DeleteCommand(connection, entity);
        }

        /// <summary>
        /// Builds the command that deletes the <typeparamref name="TEntity"/> row with the specified identifier.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="id">
        /// The identifier of the row to delete. Its type must be compatible with the type of
        /// <typeparamref name="TEntity"/>'s identifier property (for instance the same type,
        /// or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the delete.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="id"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The type of <paramref name="id"/> is not compatible with the type of <typeparamref name="TEntity"/>'s identifier
        /// property.
        /// </exception>
        public static DbCommandInfo DeleteCommand<TEntity>(this SqlConnection connection, object id) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.DeleteCommand<TEntity>(connection, id);
        }

        /// <summary>
        /// Builds the command that deletes the <typeparamref name="TEntity"/> row with the specified identifier, when it is
        /// held as a <typeparamref name="TKey"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete.</typeparam>
        /// <typeparam name="TKey">
        /// The type of the identifier, which must be compatible with the type of <typeparamref name="TEntity"/>'s identifier
        /// property (for instance the same type, or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="id">The identifier of the row to delete.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the delete.</returns>
        /// <remarks>
        /// It builds the same command as the overload that takes an untyped identifier, and refuses the same identifiers. The type
        /// of the identifier is checked against <typeparamref name="TKey"/> instead of being read from the value, so prefer it when
        /// the identifier is already typed.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="id"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <typeparamref name="TKey"/> is not compatible with the type of <typeparamref name="TEntity"/>'s identifier property.
        /// </exception>
        public static DbCommandInfo DeleteCommand<TEntity, TKey>(this SqlConnection connection, TKey id) where TEntity : class where TKey : notnull
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.DeleteCommand<TEntity, TKey>(connection, id);
        }

        /// <summary>
        /// Builds the command that deletes every <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete rows from.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the delete.</returns>
        /// <remarks>
        /// The generated command has no <c>WHERE</c> clause and deletes every row in the table. Use one of the
        /// overloads that accepts a predicate or a filter to restrict which rows are deleted.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo DeleteCommand<TEntity>(this SqlConnection connection) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.DeleteCommand(connection, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that deletes every <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete rows from.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the deleted rows must satisfy. When <see langword="null"/>, every row is deleted.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the delete.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo DeleteCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.DeleteCommand(connection, predicate);
        }

        /// <summary>
        /// Builds the command that deletes every <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete rows from.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the deleted rows must satisfy. When <see langword="null"/>, every row is deleted.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the delete.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo DeleteCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.DeleteCommand(connection, filterNode);
        }

        /// <summary>
        /// Builds the command that inserts <paramref name="entity"/> as a new row, or updates its row if one
        /// already exists.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to upsert.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="entity">The entity to insert or update.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the upsert.</returns>
        /// <remarks>
        /// Every property that is not marked as database-generated or <see cref="NotMappedAttribute"/>
        /// is included in the <c>INSERT</c> portion of the statement;
        /// the <c>UPDATE</c> portion updates the same set of properties, except the identifier and
        /// any property marked <see cref="UpsertKeyAttribute"/>.
        /// <para>
        /// The generated command is not a single statement: it is an <c>UPDATE</c> (using a
        /// <c>WITH (UPDLOCK, HOLDLOCK)</c> table hint) that matches an existing row using the properties marked
        /// with <see cref="UpsertKeyAttribute"/> (or the entity's identifier, if none are
        /// marked), treating two <see langword="null"/> values in a key property as equal and setting every
        /// property except the identifier, any database-generated property, and the key properties themselves,
        /// followed by an <c>INSERT</c> that runs only if the <c>UPDATE</c> affected no rows. This library avoids a
        /// single <c>MERGE</c> statement here, a construct with several documented correctness issues in SQL
        /// Server.
        /// </para>
        /// <para>
        /// Because the command is two statements relying on <c>@@ROWCOUNT</c> between them, executing it safely
        /// under concurrent access requires both statements to run in the same transaction: the table hint alone
        /// does not provide this if the two statements are sent independently or auto-committed separately. The
        /// corresponding <see cref="Upsert{TEntity}(SqlConnection, TEntity, SqlTransaction?, int?)"/> execution
        /// method provides this by wrapping the command in a transaction it manages; code that executes this
        /// command directly is responsible for doing the same.
        /// </para>
        /// <para>
        /// When the identifier property is marked as database-generated and has a setter, the command also reads back the
        /// identifier of the row that is inserted or updated, with the same limits as <c>InsertCommand</c>.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entity"/> is <see langword="null"/>.
        /// </exception>
        public static DbCommandInfo UpsertCommand<TEntity>(this SqlConnection connection, TEntity entity) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.UpsertCommand(connection, entity);
        }

        /// <summary>
        /// Builds the commands that retrieve the <typeparamref name="TEntity"/> rows with the specified identifiers.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="ids">
        /// The identifiers of the rows to retrieve. Neither the sequence nor any of its elements may be
        /// <see langword="null"/>, and all of them must have the same type, which must be compatible with the type of
        /// <typeparamref name="TEntity"/>'s identifier property (for instance the same type,
        /// or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </param>
        /// <param name="batchSize">
        /// The maximum number of identifiers included in a single command, capped according to SQL Server's limit of
        /// roughly 2,100 parameters per command. When less than or equal to zero, the maximum number allowed by
        /// the parameter limit is used.
        /// </param>
        /// <returns>
        /// The <see cref="DbCommandInfo"/> instances for the query, one per batch of up to <paramref name="batchSize"/>
        /// identifiers.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="ids"/> is <see langword="null"/>, or one of its
        /// elements is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The elements of <paramref name="ids"/> do not all have the same type, or that type is not compatible with the type of
        /// <typeparamref name="TEntity"/>'s identifier property.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> GetByIdRangeCommands<TEntity>(this SqlConnection connection, IEnumerable ids, int batchSize = 500) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount) : SqlDialectStrategy.Instance.MaxParameterCount;
            return [.. DbCommandStrategy.Instance.GetByIdRangeCommands<TEntity>(connection, ids, batchSize, 0)];
        }

        /// <summary>
        /// Builds the commands that retrieve the <typeparamref name="TEntity"/> rows with the specified identifiers, when they are
        /// held as a <typeparamref name="TKey"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TKey">
        /// The type of the identifiers, which must be compatible with the type of <typeparamref name="TEntity"/>'s identifier
        /// property (for instance the same type, or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="ids">
        /// The identifiers of the rows to retrieve. Neither the sequence nor any of its elements may be
        /// <see langword="null"/>.
        /// </param>
        /// <param name="batchSize">
        /// The maximum number of identifiers included in a single command, capped according to SQL Server's limit of
        /// roughly 2,100 parameters per command. When less than or equal to zero, the maximum number allowed by
        /// the parameter limit is used.
        /// </param>
        /// <returns>
        /// The <see cref="DbCommandInfo"/> instances for the query, one per batch of up to <paramref name="batchSize"/>
        /// identifiers.
        /// </returns>
        /// <remarks>
        /// It builds the same commands as the overload that takes a non-generic sequence, and refuses the same identifiers.
        /// Because the type of the identifiers is known, it is checked once instead of once per identifier and the identifiers
        /// are not boxed, so prefer it when they are already typed, for instance in an <c>int[]</c>.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="ids"/> is <see langword="null"/>, or one of its
        /// elements is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <typeparamref name="TKey"/> is not compatible with the type of <typeparamref name="TEntity"/>'s identifier property.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> GetByIdRangeCommands<TEntity, TKey>(this SqlConnection connection, IEnumerable<TKey> ids, int batchSize = 500) where TEntity : class where TKey : notnull
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount) : SqlDialectStrategy.Instance.MaxParameterCount;
            return [.. DbCommandStrategy.Instance.GetByIdRangeCommands<TEntity, TKey>(connection, ids, batchSize, 0)];
        }

        /// <summary>
        /// Builds the commands that update every column, except the identifier, any database-generated property,
        /// and any property marked <see cref="NotMappedAttribute"/>, of each of the specified entities' rows.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to update.</typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="entities">The entities whose current property values are written back to their rows.</param>
        /// <param name="batchSize">
        /// The maximum number of entities updated by a single command, capped according to SQL Server's limit of
        /// roughly 2,100 parameters per command. When less than or equal to zero, the maximum number allowed by
        /// the parameter limit is used.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> instances for the update.</returns>
        /// <remarks>
        /// Each generated command is an <c>UPDATE ... FROM</c> statement that joins the target table to a
        /// <c>VALUES</c>-derived source table on identifier, and updates matched rows; rows with no match in the
        /// table are left untouched, and no new rows are inserted.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entities"/> is <see langword="null"/>.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> UpdateRangeCommands<TEntity>(this SqlConnection connection, IEnumerable<TEntity> entities, int batchSize = 500) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            ImmutableArray<PropertyInfo> updateRangeProperties = EntityInfoCache<TEntity>.UpdateRangeProperties;
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount / updateRangeProperties.Length) : SqlDialectStrategy.Instance.MaxParameterCount / updateRangeProperties.Length;

            return [.. DbCommandStrategy.Instance.UpdateRangeCommands(connection, entities, batchSize, 0)];
        }

        /// <summary>
        /// Builds the commands that insert each of the specified entities as a new row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to insert.</typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="entities">The entities to insert.</param>
        /// <param name="populateIds">
        /// <see langword="true"/> to build commands that also return the key the database generates for each entity, in
        /// the order of <paramref name="entities"/>, as <c>InsertRange</c> does to set it on them. It requires the key to
        /// be marked with <see cref="DatabaseGeneratedAttribute"/> and to have a setter.
        /// </param>
        /// <param name="batchSize">
        /// The maximum number of entities inserted by a single command, capped according to SQL Server's limits of
        /// 1,000 rows per <c>INSERT ... VALUES</c> statement and roughly 2,100 parameters per command. When less than
        /// or equal to zero, the maximum number allowed by these limits is used.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> instances for the insert.</returns>
        /// <remarks>
        /// Every property that is not marked <see cref="NotMappedAttribute"/> or as database-generated
        /// is included in the generated <c>INSERT</c>, including the identifier property
        /// unless it is itself database-generated.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entities"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <paramref name="populateIds"/> is <see langword="true"/> and the key is not marked with
        /// <see cref="DatabaseGeneratedAttribute"/>, has no setter, or can't be returned by the database.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> InsertRangeCommands<TEntity>(this SqlConnection connection, IEnumerable<TEntity> entities, bool populateIds = false, int batchSize = 500) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount / insertProperties.Length) : SqlDialectStrategy.Instance.MaxParameterCount / insertProperties.Length;

            return [.. DbCommandStrategy.Instance.InsertRangeCommands(connection, entities, populateIds, batchSize, SqlDialectStrategy.Instance.MaxInsertRowCount)];
        }

        /// <summary>
        /// Builds the commands that delete each of the specified entities' rows.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete.</typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="entities">The entities whose rows are deleted, matched by their identifiers.</param>
        /// <param name="batchSize">
        /// The maximum number of identifiers included in a single command, capped according to SQL Server's limit of
        /// roughly 2,100 parameters per command. When less than or equal to zero, the maximum number allowed by
        /// the parameter limit is used.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> instances for the delete.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entities"/> is <see langword="null"/>.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> DeleteRangeCommands<TEntity>(this SqlConnection connection, IEnumerable<TEntity> entities, int batchSize = 500) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount) : SqlDialectStrategy.Instance.MaxParameterCount;
            return [.. DbCommandStrategy.Instance.DeleteRangeCommands(connection, entities, batchSize, 0)];
        }

        /// <summary>
        /// Builds the commands that delete the <typeparamref name="TEntity"/> rows with the specified identifiers.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete.</typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="ids">
        /// The identifiers of the rows to delete. Neither the sequence nor any of its elements may be
        /// <see langword="null"/>, and all of them must have the same type, which must be compatible with the type of
        /// <typeparamref name="TEntity"/>'s identifier property (for instance the same type,
        /// or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </param>
        /// <param name="batchSize">
        /// The maximum number of identifiers included in a single command, capped according to SQL Server's limit of
        /// roughly 2,100 parameters per command. When less than or equal to zero, the maximum number allowed by
        /// the parameter limit is used.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> instances for the delete.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="ids"/> is <see langword="null"/>, or one of its
        /// elements is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The elements of <paramref name="ids"/> do not all have the same type, or that type is not compatible with the type of
        /// <typeparamref name="TEntity"/>'s identifier property.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> DeleteRangeCommands<TEntity>(this SqlConnection connection, IEnumerable ids, int batchSize = 500) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount) : SqlDialectStrategy.Instance.MaxParameterCount;
            return [.. DbCommandStrategy.Instance.DeleteRangeCommands<TEntity>(connection, ids, batchSize, 0)];
        }

        /// <summary>
        /// Builds the commands that delete the <typeparamref name="TEntity"/> rows with the specified identifiers, when they are
        /// held as a <typeparamref name="TKey"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to delete.</typeparam>
        /// <typeparam name="TKey">
        /// The type of the identifiers, which must be compatible with the type of <typeparamref name="TEntity"/>'s identifier
        /// property (for instance the same type, or a <c>short</c>, <c>int</c> or <c>long</c> for an integer key).
        /// </typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="ids">
        /// The identifiers of the rows to delete. Neither the sequence nor any of its elements may be
        /// <see langword="null"/>.
        /// </param>
        /// <param name="batchSize">
        /// The maximum number of identifiers included in a single command, capped according to SQL Server's limit of
        /// roughly 2,100 parameters per command. When less than or equal to zero, the maximum number allowed by
        /// the parameter limit is used.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> instances for the delete.</returns>
        /// <remarks>
        /// It builds the same commands as the overload that takes a non-generic sequence, and refuses the same identifiers.
        /// Because the type of the identifiers is known, it is checked once instead of once per identifier and the identifiers
        /// are not boxed, so prefer it when they are already typed, for instance in an <c>int[]</c>.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="ids"/> is <see langword="null"/>, or one of its
        /// elements is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <typeparamref name="TKey"/> is not compatible with the type of <typeparamref name="TEntity"/>'s identifier property.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> DeleteRangeCommands<TEntity, TKey>(this SqlConnection connection, IEnumerable<TKey> ids, int batchSize = 500) where TEntity : class where TKey : notnull
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount) : SqlDialectStrategy.Instance.MaxParameterCount;
            return [.. DbCommandStrategy.Instance.DeleteRangeCommands<TEntity, TKey>(connection, ids, batchSize, 0)];
        }

        /// <summary>
        /// Builds the commands that insert each of the specified entities as a new row, or update its row if one
        /// already exists.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to upsert.</typeparam>
        /// <param name="connection">The connection used to build the commands.</param>
        /// <param name="entities">The entities to insert or update.</param>
        /// <param name="populateIds">
        /// <see langword="true"/> to build commands that also return the key of the row of each entity, whether it is
        /// inserted or updated, in the order of <paramref name="entities"/>, as <c>UpsertRange</c> does to set it on them.
        /// It requires the key to be marked with <see cref="DatabaseGeneratedAttribute"/> and to have a setter.
        /// </param>
        /// <param name="batchSize">
        /// The maximum number of entities upserted by a single command, capped according to SQL Server's limit of
        /// roughly 2,100 parameters per command. When less than or equal to zero, the maximum number allowed by
        /// the parameter limit is used.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> instances for the upsert.</returns>
        /// <remarks>
        /// Every property that is not marked as database-generated or <see cref="NotMappedAttribute"/>
        /// is included in the <c>INSERT</c> portion of each row;
        /// the <c>UPDATE</c> portion updates the same set of properties, except the identifier and
        /// any property marked <see cref="UpsertKeyAttribute"/>.
        /// <para>
        /// Each generated command is two statements: an <c>UPDATE ... FROM</c> that joins the target table to a
        /// <c>VALUES</c>-derived source table, matching rows using the properties marked with
        /// <see cref="UpsertKeyAttribute"/> (or the entity's identifier, if none are
        /// marked), treating two <see langword="null"/> values in a key property as equal, followed by an
        /// <c>INSERT ... WHERE NOT EXISTS</c> (using a <c>WITH (UPDLOCK, HOLDLOCK)</c> table hint) that inserts only
        /// the entities with no matching row. On a match, every property is updated except the identifier, any
        /// database-generated property, and the key properties themselves.
        /// </para>
        /// <para>
        /// When <paramref name="populateIds"/> is <see langword="true"/>, the two statements are followed by a
        /// <c>SELECT</c> that reads the keys. If the key is not a number, such as a <c>UNIQUEIDENTIFIER</c>, each entity has
        /// an <c>UPDATE</c> and an <c>INSERT</c> of its own instead.
        /// </para>
        /// <para>
        /// As with the single-entity upsert, executing both statements safely under concurrent access requires them
        /// to run in the same transaction; the corresponding
        /// <see cref="UpsertRange{TEntity}(SqlConnection, IEnumerable{TEntity}, bool, int, SqlTransaction?, int?)"/>
        /// execution method provides this, and code that executes these commands directly is responsible for doing
        /// the same.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="entities"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <paramref name="populateIds"/> is <see langword="true"/> and the key is not marked with
        /// <see cref="DatabaseGeneratedAttribute"/>, has no setter, or can't be returned by the database.
        /// </exception>
        public static IReadOnlyList<DbCommandInfo> UpsertRangeCommands<TEntity>(this SqlConnection connection, IEnumerable<TEntity> entities, bool populateIds = false, int batchSize = 500) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            ImmutableArray<PropertyInfo> updateInsertProperties = EntityInfoCache<TEntity>.UpdateInsertProperties;
            batchSize = batchSize > 0 ? Math.Min(batchSize, SqlDialectStrategy.Instance.MaxParameterCount / updateInsertProperties.Length) : SqlDialectStrategy.Instance.MaxParameterCount / updateInsertProperties.Length;

            return [.. DbCommandStrategy.Instance.UpsertRangeCommands(connection, entities, populateIds, batchSize, 0)];
        }

        /// <summary>
        /// Builds the command that determines whether any <typeparamref name="TEntity"/> row exists.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo ExistsCommand<TEntity>(this SqlConnection connection) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.ExistsCommand(connection, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that determines whether any <typeparamref name="TEntity"/> row matching the specified
        /// predicate exists.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the matched row must satisfy. When <see langword="null"/>, any row counts as a match.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo ExistsCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.ExistsCommand(connection, predicate);
        }

        /// <summary>
        /// Builds the command that determines whether any <typeparamref name="TEntity"/> row matching the specified
        /// filter exists.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the matched row must satisfy. When <see langword="null"/>, any row counts as a match.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo ExistsCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.ExistsCommand(connection, filterNode);
        }

        /// <summary>
        /// Builds the command that counts every <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that counts every <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="predicate">
        /// An optional predicate the counted rows must satisfy. When <see langword="null"/>, every row is counted.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, predicate);
        }

        /// <summary>
        /// Builds the command that counts every <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="filterNode">
        /// An optional filter the counted rows must satisfy. When <see langword="null"/>, every row is counted.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, filterNode);
        }

        /// <summary>
        /// Builds the command that counts the <typeparamref name="TEntity"/> rows in which the selected property is
        /// not <see langword="null"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to count, for example <c>x =&gt; x.Discount</c>.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, object?>> selector) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, selector, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that counts the <typeparamref name="TEntity"/> rows, matching the specified predicate,
        /// in which the selected property is not <see langword="null"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to count, for example <c>x =&gt; x.Discount</c>.</param>
        /// <param name="predicate">
        /// An optional predicate the counted rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, object?>> selector, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, selector, predicate);
        }

        /// <summary>
        /// Builds the command that counts the <typeparamref name="TEntity"/> rows, matching the specified filter,
        /// in which the selected property is not <see langword="null"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to count, for example <c>x =&gt; x.Discount</c>.</param>
        /// <param name="filterNode">
        /// An optional filter the counted rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, object?>> selector, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, selector, filterNode);
        }

        /// <summary>
        /// Builds the command that counts the <typeparamref name="TEntity"/> rows in which the named property is not
        /// <see langword="null"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to count.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, string propertyName) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, propertyName, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that counts the <typeparamref name="TEntity"/> rows, matching the specified predicate,
        /// in which the named property is not <see langword="null"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to count.</param>
        /// <param name="predicate">
        /// An optional predicate the counted rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, string propertyName, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, propertyName, predicate);
        }

        /// <summary>
        /// Builds the command that counts the <typeparamref name="TEntity"/> rows, matching the specified filter, in
        /// which the named property is not <see langword="null"/>.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to count.</param>
        /// <param name="filterNode">
        /// An optional filter the counted rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo CountCommand<TEntity>(this SqlConnection connection, string propertyName, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.CountCommand(connection, propertyName, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the average of the selected property across every <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to average, for example <c>x =&gt; x.Price</c>.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command casts the computed average to a string; parsing it back into a
        /// <see cref="decimal"/> is the responsibility of whichever code executes the command (the library's own
        /// execution methods do this automatically).
        /// <para>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Avg</c>/<c>AvgAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </para>
        /// <para>
        /// When the averaged column is <c>int</c>/<c>smallint</c>/<c>tinyint</c>/<c>bigint</c>-typed: SQL Server's
        /// own <c>AVG</c> returns the same exact numeric type as its input, so this still returns a truncated,
        /// whole-number result, identical to what a hand-written <c>AVG(column)</c> query returns. This library
        /// does not alter that native behavior.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        public static DbCommandInfo AvgCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, decimal?>> selector) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.AvgCommand(connection, selector, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the average of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to average, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command casts the computed average to a string; parsing it back into a
        /// <see cref="decimal"/> is the responsibility of whichever code executes the command (the library's own
        /// execution methods do this automatically).
        /// <para>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Avg</c>/<c>AvgAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </para>
        /// <para>
        /// When the averaged column is <c>int</c>/<c>smallint</c>/<c>tinyint</c>/<c>bigint</c>-typed: SQL Server's
        /// own <c>AVG</c> returns the same exact numeric type as its input, so this still returns a truncated,
        /// whole-number result, identical to what a hand-written <c>AVG(column)</c> query returns. This library
        /// does not alter that native behavior.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo AvgCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, decimal?>> selector, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.AvgCommand(connection, selector, predicate);
        }

        /// <summary>
        /// Builds the command that computes the average of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to average, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command casts the computed average to a string; parsing it back into a
        /// <see cref="decimal"/> is the responsibility of whichever code executes the command (the library's own
        /// execution methods do this automatically).
        /// <para>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Avg</c>/<c>AvgAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </para>
        /// <para>
        /// When the averaged column is <c>int</c>/<c>smallint</c>/<c>tinyint</c>/<c>bigint</c>-typed: SQL Server's
        /// own <c>AVG</c> returns the same exact numeric type as its input, so this still returns a truncated,
        /// whole-number result, identical to what a hand-written <c>AVG(column)</c> query returns. This library
        /// does not alter that native behavior.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo AvgCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, decimal?>> selector, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.AvgCommand(connection, selector, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the average of the named property across every
        /// <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to average.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command casts the computed average to a string; parsing it back into a
        /// <see cref="decimal"/> is the responsibility of whichever code executes the command (the library's own
        /// execution methods do this automatically).
        /// <para>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Avg</c>/<c>AvgAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </para>
        /// <para>
        /// When the averaged column is <c>int</c>/<c>smallint</c>/<c>tinyint</c>/<c>bigint</c>-typed: SQL Server's
        /// own <c>AVG</c> returns the same exact numeric type as its input, so this still returns a truncated,
        /// whole-number result, identical to what a hand-written <c>AVG(column)</c> query returns. This library
        /// does not alter that native behavior.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        public static DbCommandInfo AvgCommand<TEntity>(this SqlConnection connection, string propertyName) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.AvgCommand(connection, propertyName, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the average of the named property across every
        /// <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to average.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command casts the computed average to a string; parsing it back into a
        /// <see cref="decimal"/> is the responsibility of whichever code executes the command (the library's own
        /// execution methods do this automatically).
        /// <para>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Avg</c>/<c>AvgAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </para>
        /// <para>
        /// When the averaged column is <c>int</c>/<c>smallint</c>/<c>tinyint</c>/<c>bigint</c>-typed: SQL Server's
        /// own <c>AVG</c> returns the same exact numeric type as its input, so this still returns a truncated,
        /// whole-number result, identical to what a hand-written <c>AVG(column)</c> query returns. This library
        /// does not alter that native behavior.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo AvgCommand<TEntity>(this SqlConnection connection, string propertyName, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.AvgCommand(connection, propertyName, predicate);
        }

        /// <summary>
        /// Builds the command that computes the average of the named property across every
        /// <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to average.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// The generated command casts the computed average to a string; parsing it back into a
        /// <see cref="decimal"/> is the responsibility of whichever code executes the command (the library's own
        /// execution methods do this automatically).
        /// <para>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Avg</c>/<c>AvgAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </para>
        /// <para>
        /// When the averaged column is <c>int</c>/<c>smallint</c>/<c>tinyint</c>/<c>bigint</c>-typed: SQL Server's
        /// own <c>AVG</c> returns the same exact numeric type as its input, so this still returns a truncated,
        /// whole-number result, identical to what a hand-written <c>AVG(column)</c> query returns. This library
        /// does not alter that native behavior.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo AvgCommand<TEntity>(this SqlConnection connection, string propertyName, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.AvgCommand(connection, propertyName, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the sum of the selected property across every <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to sum, for example <c>x =&gt; x.Price</c>.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Sum</c>/<c>SumAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        public static DbCommandInfo SumCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, decimal?>> selector) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.SumCommand(connection, selector, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the sum of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to sum, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Sum</c>/<c>SumAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo SumCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, decimal?>> selector, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.SumCommand(connection, selector, predicate);
        }

        /// <summary>
        /// Builds the command that computes the sum of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to sum, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Sum</c>/<c>SumAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo SumCommand<TEntity>(this SqlConnection connection, Expression<Func<TEntity, decimal?>> selector, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.SumCommand(connection, selector, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the sum of the named property across every <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to sum.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Sum</c>/<c>SumAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        public static DbCommandInfo SumCommand<TEntity>(this SqlConnection connection, string propertyName) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.SumCommand(connection, propertyName, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the sum of the named property across every <typeparamref name="TEntity"/>
        /// row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to sum.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Sum</c>/<c>SumAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo SumCommand<TEntity>(this SqlConnection connection, string propertyName, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.SumCommand(connection, propertyName, predicate);
        }

        /// <summary>
        /// Builds the command that computes the sum of the named property across every <typeparamref name="TEntity"/>
        /// row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to sum.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <remarks>
        /// Building this command requires the database's metadata for <typeparamref name="TEntity"/> to
        /// already be loaded on <paramref name="connection"/>. Call <c>LoadDbCache</c> or <c>LoadDbCacheAsync</c>
        /// first; the corresponding <c>Sum</c>/<c>SumAsync</c> execution methods in this class do this
        /// automatically and do not have this requirement.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The metadata for <typeparamref name="TEntity"/> has not been loaded on <paramref name="connection"/>.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo SumCommand<TEntity>(this SqlConnection connection, string propertyName, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.SumCommand(connection, propertyName, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the minimum value of the selected property across every
        /// <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type of the selected property.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to evaluate, for example <c>x =&gt; x.Price</c>.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        public static DbCommandInfo MinCommand<TEntity, TProperty>(this SqlConnection connection, Expression<Func<TEntity, TProperty?>> selector) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MinCommand(connection, selector, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the minimum value of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type of the selected property.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to evaluate, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo MinCommand<TEntity, TProperty>(this SqlConnection connection, Expression<Func<TEntity, TProperty?>> selector, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MinCommand(connection, selector, predicate);
        }

        /// <summary>
        /// Builds the command that computes the minimum value of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type of the selected property.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to evaluate, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo MinCommand<TEntity, TProperty>(this SqlConnection connection, Expression<Func<TEntity, TProperty?>> selector, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MinCommand(connection, selector, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the minimum value of the named property across every
        /// <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type the result is read as: the property's own type, or a wider numeric type.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to evaluate.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>, or <typeparamref name="TProperty"/>
        /// cannot hold the values of that property.
        /// </exception>
        public static DbCommandInfo MinCommand<TEntity, TProperty>(this SqlConnection connection, string propertyName) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MinCommand<TEntity, TProperty>(connection, propertyName, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the minimum value of the named property across every
        /// <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type the result is read as: the property's own type, or a wider numeric type.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to evaluate.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>, or <typeparamref name="TProperty"/>
        /// cannot hold the values of that property.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo MinCommand<TEntity, TProperty>(this SqlConnection connection, string propertyName, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MinCommand<TEntity, TProperty>(connection, propertyName, predicate);
        }

        /// <summary>
        /// Builds the command that computes the minimum value of the named property across every
        /// <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type the result is read as: the property's own type, or a wider numeric type.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to evaluate.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>, or <typeparamref name="TProperty"/>
        /// cannot hold the values of that property.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo MinCommand<TEntity, TProperty>(this SqlConnection connection, string propertyName, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MinCommand<TEntity, TProperty>(connection, propertyName, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the maximum value of the selected property across every
        /// <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type of the selected property.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to evaluate, for example <c>x =&gt; x.Price</c>.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        public static DbCommandInfo MaxCommand<TEntity, TProperty>(this SqlConnection connection, Expression<Func<TEntity, TProperty?>> selector) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MaxCommand(connection, selector, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the maximum value of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type of the selected property.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to evaluate, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo MaxCommand<TEntity, TProperty>(this SqlConnection connection, Expression<Func<TEntity, TProperty?>> selector, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MaxCommand(connection, selector, predicate);
        }

        /// <summary>
        /// Builds the command that computes the maximum value of the selected property across every
        /// <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type of the selected property.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="selector">An expression selecting the property to evaluate, for example <c>x =&gt; x.Price</c>.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="selector"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="selector"/> does not select a simple property.</exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo MaxCommand<TEntity, TProperty>(this SqlConnection connection, Expression<Func<TEntity, TProperty?>> selector, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MaxCommand(connection, selector, filterNode);
        }

        /// <summary>
        /// Builds the command that computes the maximum value of the named property across every
        /// <typeparamref name="TEntity"/> row.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type the result is read as: the property's own type, or a wider numeric type.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to evaluate.</param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>, or <typeparamref name="TProperty"/>
        /// cannot hold the values of that property.
        /// </exception>
        public static DbCommandInfo MaxCommand<TEntity, TProperty>(this SqlConnection connection, string propertyName) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MaxCommand<TEntity, TProperty>(connection, propertyName, (IFilterNode<TEntity>?)null);
        }

        /// <summary>
        /// Builds the command that computes the maximum value of the named property across every
        /// <typeparamref name="TEntity"/> row matching the specified predicate.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type the result is read as: the property's own type, or a wider numeric type.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to evaluate.</param>
        /// <param name="predicate">
        /// An optional predicate the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>, or <typeparamref name="TProperty"/>
        /// cannot hold the values of that property.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="predicate"/> uses an expression shape that the SQL translator does not support.
        /// </exception>
        public static DbCommandInfo MaxCommand<TEntity, TProperty>(this SqlConnection connection, string propertyName, Expression<Func<TEntity, bool>>? predicate) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MaxCommand<TEntity, TProperty>(connection, propertyName, predicate);
        }

        /// <summary>
        /// Builds the command that computes the maximum value of the named property across every
        /// <typeparamref name="TEntity"/> row matching the specified filter.
        /// </summary>
        /// <typeparam name="TEntity">The entity type to query.</typeparam>
        /// <typeparam name="TProperty">The type the result is read as: the property's own type, or a wider numeric type.</typeparam>
        /// <param name="connection">The connection used to build the command.</param>
        /// <param name="propertyName">The name of the property to evaluate.</param>
        /// <param name="filterNode">
        /// An optional filter the considered rows must satisfy. When <see langword="null"/>, every row is considered.
        /// </param>
        /// <returns>The <see cref="DbCommandInfo"/> for the query.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="connection"/> or <paramref name="propertyName"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="propertyName"/> does not match a property on <typeparamref name="TEntity"/>, or <typeparamref name="TProperty"/>
        /// cannot hold the values of that property.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// <paramref name="filterNode"/> is not one of the node types defined by this library, and the SQL
        /// translator does not know how to translate it.
        /// </exception>
        public static DbCommandInfo MaxCommand<TEntity, TProperty>(this SqlConnection connection, string propertyName, IFilterNode<TEntity>? filterNode) where TEntity : class
        {
            DbCommandStrategy.Instance.LoadRuntimeCache<TEntity>(connection);
            return DbCommandStrategy.Instance.MaxCommand<TEntity, TProperty>(connection, propertyName, filterNode);
        }
    }
}
