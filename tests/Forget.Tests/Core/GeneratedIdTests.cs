using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.Core
{
    /// <summary>
    /// The entity decides whether <c>Insert</c> reads the key back: only a key marked with <c>[DatabaseGenerated]</c> and
    /// with a setter is read. The dialect then says how the database gives it back, or that it cannot.
    /// </summary>
    public class GeneratedIdTests
    {
        private sealed class AssignedKey
        {
            public int Id { get; set; }
        }

        private sealed class NoneKey
        {
            [DatabaseGenerated(DatabaseGeneratedOption.None)]
            public int Id { get; set; }
        }

        private sealed class GeneratedColumnOnly
        {
            public int Id { get; set; }

            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Number { get; set; }
        }

        private sealed class ReadOnlyKey
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; }
        }

        private sealed class NumericKey
        {
            [Key]
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public long? Code { get; init; }
        }

        private sealed class ComputedKey
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
            public int Id { get; set; }
        }

        private sealed class GuidKey
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public Guid Id { get; set; }
        }

        private sealed class NaturalKey
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; set; }

            [UpsertKey]
            public string Sku { get; set; } = string.Empty;
        }

        private static void AssertSources<TEntity>(GeneratedIdSource mySql, GeneratedIdSource oracle, GeneratedIdSource postgreSql, GeneratedIdSource sqlite, GeneratedIdSource sqlServer) where TEntity : class
        {
            Assert.Equal(mySql, Forget.MySql.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
            Assert.Equal(oracle, Forget.Oracle.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
            Assert.Equal(postgreSql, Forget.PostgreSql.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
            Assert.Equal(sqlite, Forget.Sqlite.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
            Assert.Equal(sqlServer, Forget.SqlServer.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
        }

        private static void AssertNeverRead<TEntity>() where TEntity : class
        {
            Assert.Null(EntityInfoCache<TEntity>.GeneratedIdSetter);
            AssertSources<TEntity>(GeneratedIdSource.None, GeneratedIdSource.None, GeneratedIdSource.None, GeneratedIdSource.None, GeneratedIdSource.None);
        }

        [Fact]
        public void AKeyThatIsNotGenerated_IsNeverRead()
        {
            AssertNeverRead<AssignedKey>();
            AssertNeverRead<NoneKey>();
            AssertNeverRead<GeneratedColumnOnly>();
        }

        [Fact]
        public void AGeneratedKeyWithoutASetter_IsNeverRead()
        {
            AssertNeverRead<ReadOnlyKey>();
        }

        [Fact]
        public void ANumericKey_IsReadByEveryProvider()
        {
            AssertSources<NumericKey>(GeneratedIdSource.ResultSet, GeneratedIdSource.OutputParameter, GeneratedIdSource.ResultSet, GeneratedIdSource.ResultSet, GeneratedIdSource.OutputParameter);
        }

        [Fact]
        public void AComputedKey_IsNotTakenFromTheIdentityOfTheTable()
        {
            AssertSources<ComputedKey>(GeneratedIdSource.None, GeneratedIdSource.OutputParameter, GeneratedIdSource.ResultSet, GeneratedIdSource.ResultSet, GeneratedIdSource.ResultSet);
        }

        [Fact]
        public void AGuidKey_IsReadWhereTheDatabaseGivesItBack()
        {
            AssertSources<GuidKey>(GeneratedIdSource.None, GeneratedIdSource.None, GeneratedIdSource.ResultSet, GeneratedIdSource.ResultSet, GeneratedIdSource.ResultSet);
        }

        [Fact]
        public void AnUpsertKey_IsGeneratedOnlyWhenTheDatabaseAssignsIt()
        {
            Assert.Equal([nameof(NumericKey.Code)], EntityInfoCache<NumericKey>.GeneratedUpsertKeyProperties.Select(x => x.Name));
            Assert.Equal([nameof(ReadOnlyKey.Id)], EntityInfoCache<ReadOnlyKey>.GeneratedUpsertKeyProperties.Select(x => x.Name));
            Assert.Empty(EntityInfoCache<NaturalKey>.GeneratedUpsertKeyProperties);
            Assert.Empty(EntityInfoCache<AssignedKey>.GeneratedUpsertKeyProperties);
            Assert.Empty(EntityInfoCache<ComputedKey>.GeneratedUpsertKeyProperties);
        }

        [Fact]
        public void AKey_HasAValue_OnlyWhenItIsNotTheDefaultOfItsType()
        {
            object?[] unset = [null, 0, 0L, 0m, 0d, (byte)0, 0UL, Guid.Empty, string.Empty, Array.Empty<byte>(), DayOfWeek.Sunday, default(DateTime)];
            object?[] set = [1, -1, 5L, 0.5m, 0.1d, (byte)1, ulong.MaxValue, Guid.NewGuid(), "0", new byte[] { 0 }, DayOfWeek.Monday, new Uri("https://example.com")];

            Assert.All(unset, x => Assert.False(PropertyHelper.IsAssigned(x)));
            Assert.All(set, x => Assert.True(PropertyHelper.IsAssigned(x)));
        }

        [Fact]
        public void TheSetter_WritesANullableInitOnlyKey()
        {
            NumericKey entity = new();

            EntityInfoCache<NumericKey>.GeneratedIdSetter!(entity, 42L);

            Assert.Equal(42L, entity.Code);
        }
    }
}
