using Forget.Core.Caching;
using Forget.Core.Models;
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

        private static void AssertSources<TEntity>(GeneratedIdSource mySql, GeneratedIdSource oracle, GeneratedIdSource postgreSql, GeneratedIdSource sqlServer) where TEntity : class
        {
            Assert.Equal(mySql, Forget.MySql.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
            Assert.Equal(oracle, Forget.Oracle.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
            Assert.Equal(postgreSql, Forget.PostgreSql.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
            Assert.Equal(sqlServer, Forget.SqlServer.Strategies.SqlDialectStrategy.Instance.GetGeneratedIdSource<TEntity>());
        }

        private static void AssertNeverRead<TEntity>() where TEntity : class
        {
            Assert.Null(EntityInfoCache<TEntity>.GeneratedIdSetter);
            AssertSources<TEntity>(GeneratedIdSource.None, GeneratedIdSource.None, GeneratedIdSource.None, GeneratedIdSource.None);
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
            AssertSources<NumericKey>(GeneratedIdSource.ResultSet, GeneratedIdSource.OutputParameter, GeneratedIdSource.ResultSet, GeneratedIdSource.OutputParameter);
        }

        [Fact]
        public void AComputedKey_IsNotTakenFromTheIdentityOfTheTable()
        {
            AssertSources<ComputedKey>(GeneratedIdSource.None, GeneratedIdSource.OutputParameter, GeneratedIdSource.ResultSet, GeneratedIdSource.ResultSet);
        }

        [Fact]
        public void AGuidKey_IsReadWhereTheDatabaseGivesItBack()
        {
            AssertSources<GuidKey>(GeneratedIdSource.None, GeneratedIdSource.None, GeneratedIdSource.ResultSet, GeneratedIdSource.ResultSet);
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
