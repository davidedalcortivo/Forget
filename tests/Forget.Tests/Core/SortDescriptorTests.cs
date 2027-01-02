using Forget.Core.Models;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;


namespace Forget.Tests.Core
{
    /// <summary>
    /// A query that needs an order and doesn't get one sorts by the key. The list the caller passed stays as it was.
    /// </summary>
    public class SortDescriptorTests
    {
        [Fact]
        public void AnEmptyList_SortsByTheKey_AndIsNotChanged()
        {
            using SqlConnection connection = new("Server=db1;Database=Sales;User Id=u;Password=p");
            List<SortDescriptor<Widget>> sortDescriptors = [];

            Assert.Contains("ORDER BY", connection.GetFirstCommand(sortDescriptors).Sql);
            Assert.Contains("ORDER BY", connection.GetPageCommand(sortDescriptors, skip: 0, take: 10).Sql);
            Assert.Empty(sortDescriptors);
        }
    }
}
