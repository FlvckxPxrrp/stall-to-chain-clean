using StallToChain.Domain;

namespace StallToChain.Data.Entities;

public sealed class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public CategoryCode Category { get; set; }
    public int MinStage { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal BasePrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public int BaseDemand { get; set; }
    public decimal Elasticity { get; set; }
    public int? LastElasticityDay { get; set; }
    public string? LastElasticityMessage { get; set; }
}
