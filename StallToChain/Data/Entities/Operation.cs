using StallToChain.Domain;

namespace StallToChain.Data.Entities;

public sealed class Operation
{
    public long Id { get; set; }
    public int GameDay { get; set; }
    public OperationType Type { get; set; }
    public int? StoreId { get; set; }
    public Store? Store { get; set; }
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public int Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal CashDelta { get; set; }
    public int StockDelta { get; set; }
    public OperationSource Source { get; set; }
}
