using Forget.Core.Models;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.PostgreSql
{
    /// <summary>
    /// A row matched by <c>Code</c>, with an identifier that the database generates and a <c>Total</c> that it computes.
    /// Forget reads both and writes neither.
    /// </summary>
    [Table("ComputedRow", Schema = "dbo")]
    internal sealed class ComputedRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [UpsertKey]
        public string Code { get; set; } = string.Empty;

        public int Quantity { get; set; }

        public decimal Price { get; set; }

        [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
        public decimal Total { get; set; }
    }
}
