namespace BuildingBlocks.Domain;

/// <summary>
/// Thrown by an aggregate when an operation would break one of its business rules
/// (e.g. adding a product to a cart that has already been checked out).
/// </summary>
public class DomainException(string message) : Exception(message);
