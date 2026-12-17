namespace BuildingBlocks.Application;

/// <summary>The requested resource does not exist (or does not belong to the caller). Mapped to HTTP 404.</summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>The request conflicts with the current state of a resource. Mapped to HTTP 409.</summary>
public class ConflictException(string message, Exception? inner = null) : Exception(message, inner);
