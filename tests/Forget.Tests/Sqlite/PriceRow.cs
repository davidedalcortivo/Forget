namespace Forget.Tests.Sqlite
{
    /// <summary>
    /// Prices in columns declared as DECIMAL and NUMERIC, where SQLite keeps a whole number and a fractional one with different
    /// types.
    /// </summary>
    internal sealed class PriceRow
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal? Discount { get; set; }
    }
}
