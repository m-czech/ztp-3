namespace Carts.Application;

public sealed class CartOptions
{
    public const string SectionName = "Cart";

    /// <summary>How long a cart lives without any product being added (afterwards it is deleted).</summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromMinutes(15);
}
