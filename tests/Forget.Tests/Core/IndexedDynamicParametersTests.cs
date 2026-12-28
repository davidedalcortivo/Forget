using Dapper;
using Forget.Core.Models;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;
using System.Data;
using System.Data.Common;
using System.Reflection;


namespace Forget.Tests.Core
{
    /// <summary>
    /// Dapper asks the driver whether it already has each parameter it is about to add, and ODP.NET and SqlClient answer by
    /// scanning their whole list, so a command with 2,000 parameters took about 45 ms before it was sent. The parameters
    /// must still be the ones Dapper adds by itself.
    /// </summary>
    public class IndexedDynamicParametersTests
    {
        private enum Level
        {
            Low = 1,
            High = 2
        }

        private sealed class NumberParameter(int number) : SqlMapper.ICustomQueryParameter
        {
            public IDbCommand? Command { get; private set; }

            public void AddParameter(IDbCommand command, string name)
            {
                Command = command;

                IDbDataParameter parameter = command.CreateParameter();
                parameter.ParameterName = name;
                parameter.Value = number;
                command.Parameters.Add(parameter);
            }
        }

        // Has to be neither private nor sealed: DispatchProxy derives a class from it.
        internal class CountingProxy : DispatchProxy
        {
            public object Target { get; set; } = null!;
            public int ContainsCalls { get; private set; }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod!.Name == nameof(IDataParameterCollection.Contains))
                    ContainsCalls++;

                return targetMethod.Invoke(Target, args);
            }
        }

        private static IndexedDynamicParameters NewIndexed() => new(_ => { });

        private static DbCommand NewCommand(string provider, string sql = "")
        {
            DbConnection connection = provider switch
            {
                "MySql" => new MySqlConnection("Server=db1;Database=Sales;User ID=u;Password=p"),
                "Oracle" => new OracleConnection("User Id=SALES;Password=p;Data Source=db1:1521/XEPDB1"),
                "PostgreSql" => new NpgsqlConnection("Host=db1;Database=Sales;Username=u;Password=p"),
                _ => new SqlConnection("Server=db1;Database=Sales;User Id=u;Password=p")
            };

            DbCommand command = connection.CreateCommand();
            command.CommandText = sql;
            return command;
        }

        private static IEnumerable<string> Describe(DbCommand command)
        {
            return command.Parameters.Cast<DbParameter>().Select(x => $"{x.ParameterName} {x.DbType} {x.Direction} {x.Size} {x.Precision} {x.Scale} {x.Value?.GetType()} {x.Value}");
        }

        private static (DbCommand Expected, DbCommand Actual) AddBoth(string provider, string sql, Action<DynamicParameters> fill)
        {
            DynamicParameters dapperParameters = new();
            IndexedDynamicParameters indexedParameters = NewIndexed();
            fill(dapperParameters);
            fill(indexedParameters);

            DbCommand expected = NewCommand(provider, sql);
            DbCommand actual = NewCommand(provider, sql);
            dapperParameters.AddParameters(expected);
            indexedParameters.AddParameters(actual);

            return (expected, actual);
        }

        [Theory]
        [InlineData("MySql")]
        [InlineData("Oracle")]
        [InlineData("PostgreSql")]
        [InlineData("SqlServer")]
        public void TheParameters_AreTheOnesDapperAdds(string provider)
        {
            (DbCommand expected, DbCommand actual) = AddBoth(provider, "SELECT 1", x =>
            {
                x.Add("Int_0", 1);
                x.Add("Long_0", 2L);
                x.Add("Decimal_0", 12.345m);
                x.Add("Double_0", 1.5);
                x.Add("Text_0", "text");
                x.Add("LongText_0", new string('x', 5_000));
                x.Add("Null_0", null);
                x.Add("NullBytes_0", null, DbType.Binary);
                x.Add("Bytes_0", new byte[] { 1, 2, 3 });
                x.Add("Moment_0", new DateTime(2026, 12, 28, 10, 20, 30, DateTimeKind.Unspecified));
                x.Add("Level_0", Level.High);
                x.Add("Out_0", null, DbType.Decimal, ParameterDirection.Output);
                x.Add("Sized_0", "text", DbType.AnsiString, ParameterDirection.Input, 20);
            });

            Assert.Equal(13, actual.Parameters.Count);
            Assert.Equal(Describe(expected), Describe(actual));
        }

        [Theory]
        [InlineData("MySql", "SELECT 1 WHERE 1 IN @Ids")]
        [InlineData("Oracle", "SELECT 1 FROM DUAL WHERE 1 IN :Ids")]
        [InlineData("PostgreSql", "SELECT 1 WHERE 1 = ANY(@Ids)")]
        [InlineData("SqlServer", "SELECT 1 WHERE 1 IN @Ids")]
        public void AList_IsExpandedAsDapperExpandsIt(string provider, string sql)
        {
            (DbCommand expected, DbCommand actual) = AddBoth(provider, sql, x =>
            {
                x.Add("Name", "text");
                x.Add("Ids", new[] { 1, 2, 3 });
            });

            Assert.Equal(expected.CommandText, actual.CommandText);
            Assert.Equal(Describe(expected), Describe(actual));
        }

        [Theory]
        [InlineData("MySql")]
        [InlineData("Oracle")]
        [InlineData("PostgreSql")]
        [InlineData("SqlServer")]
        public void NamesThatDifferOnlyByCase_AreHandledAsDapperHandlesThem(string provider)
        {
            (DbCommand expected, DbCommand actual) = AddBoth(provider, "SELECT 1", x =>
            {
                x.Add("Code_0", 1);
                x.Add("code_0", 2);
            });

            Assert.Equal(Describe(expected), Describe(actual));
        }

        [Theory]
        [InlineData("MySql")]
        [InlineData("Oracle")]
        [InlineData("PostgreSql")]
        [InlineData("SqlServer")]
        public void AParameterTheCommandAlreadyHas_IsReused(string provider)
        {
            DbCommand command = NewCommand(provider, "SELECT 1");
            DbParameter existing = command.CreateParameter();
            existing.ParameterName = "Code_0";
            existing.Value = 1;
            command.Parameters.Add(existing);

            IndexedDynamicParameters parameters = NewIndexed();
            parameters.Add("Code_0", 2);
            parameters.AddParameters(command);

            Assert.Same(existing, Assert.Single(command.Parameters.Cast<DbParameter>()));
            Assert.Equal(2, existing.Value);
        }

        [Theory]
        [InlineData("MySql")]
        [InlineData("Oracle")]
        [InlineData("PostgreSql")]
        [InlineData("SqlServer")]
        public void ACustomParameter_ReceivesTheCommandOfTheDriver(string provider)
        {
            NumberParameter number = new(5);
            DbCommand command = NewCommand(provider, "SELECT 1");

            IndexedDynamicParameters parameters = NewIndexed();
            parameters.Add("Name_0", "text");
            parameters.Add("Number_0", number);
            parameters.AddParameters(command);

            Assert.Same(command, number.Command);
            Assert.Equal(["Name_0", "Number_0"], command.Parameters.Cast<DbParameter>().Select(x => x.ParameterName));
        }

        [Fact]
        public void AnOutputParameter_IsReadBack()
        {
            DbCommand command = NewCommand("SqlServer", "SELECT 1");

            IndexedDynamicParameters parameters = NewIndexed();
            parameters.Add("Id_0", null, DbType.Int32, ParameterDirection.Output);
            parameters.AddParameters(command);
            command.Parameters["Id_0"].Value = 7;

            Assert.Equal(7, parameters.Get<int>("Id_0"));
        }

        [Fact]
        public void TheDriver_IsNotAskedForANameItDoesNotHave()
        {
            IDataParameterCollection counted = DispatchProxy.Create<IDataParameterCollection, CountingProxy>();
            CountingProxy proxy = (CountingProxy)(object)counted;
            proxy.Target = NewCommand("Oracle").Parameters;

            IndexedParameterCollection collection = new(counted) { new OracleParameter { ParameterName = "Code_0" } };

            Assert.False(collection.Contains("Code_1"));
            Assert.Equal(0, proxy.ContainsCalls);
            Assert.True(collection.Contains("code_0"));
            Assert.Equal(1, proxy.ContainsCalls);
        }
    }
}
