using Sparrow.Api.Domain;
using Sparrow.Api.Services;

namespace Sparrow.Api.Contracts;

// ---- Requests ----
// Every property is nullable so a missing field becomes a friendly validation message
// rather than a JSON binding error.

public record ItemRequest(
    string? Sku,
    string? Name,
    string? Category,
    string? Location,
    int? PriceCents,
    int? ReorderLevel,
    int? Quantity);

public record MovementRequest(string? Type, int? Quantity, string? Note);

// ---- Responses ----
// JSON is camelCase, matching web/src/types.ts.

public record ItemResponse
{
    public int Id { get; init; }
    public string Sku { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Location { get; init; } = "";
    public int PriceCents { get; init; }
    public int Quantity { get; init; }
    public int ReorderLevel { get; init; }
    public bool LowStock { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public static ItemResponse From(Item item) => new()
    {
        Id = item.Id,
        Sku = item.Sku,
        Name = item.Name,
        Category = item.Category,
        Location = item.Location,
        PriceCents = item.PriceCents,
        Quantity = item.Quantity,
        ReorderLevel = item.ReorderLevel,
        LowStock = item.IsLowStock,
        CreatedAt = item.CreatedAt,
        UpdatedAt = item.UpdatedAt,
    };
}

public record MovementResponse(
    int Id,
    string Type,
    int QuantityChange,
    int QuantityAfter,
    string Note,
    string CreatedBy,
    DateTimeOffset CreatedAt)
{
    public static MovementResponse From(StockMovement m) =>
        new(m.Id, m.Type, m.QuantityChange, m.QuantityAfter, m.Note, m.CreatedBy, m.CreatedAt);
}

public record ItemDetailResponse : ItemResponse
{
    public List<MovementResponse> Movements { get; init; }

    public ItemDetailResponse(Item item, IEnumerable<StockMovement> movements) : base(From(item))
    {
        Movements = movements.Select(MovementResponse.From).ToList();
    }
}

public record ReorderItemResponse : ItemResponse
{
    public int SuggestedOrder { get; init; }

    public ReorderItemResponse(Item item) : base(From(item))
    {
        SuggestedOrder = InventoryService.SuggestedOrder(item);
    }
}

// ---- Errors ----
// Always { "error": { "message": "...", "fields": { "sku": "..." } } }; fields only on validation errors.

public record ApiError(string Message, Dictionary<string, string>? Fields = null);

public record ErrorEnvelope(ApiError Error);

public static class ApiErrors
{
    public static IResult Validation(Dictionary<string, string> fields) =>
        Results.Json(new ErrorEnvelope(new ApiError("Please fix the highlighted fields", fields)), statusCode: 400);

    public static IResult NotFound(string message) =>
        Results.Json(new ErrorEnvelope(new ApiError(message)), statusCode: 404);

    public static IResult Unauthorized(string message) =>
        Results.Json(new ErrorEnvelope(new ApiError(message)), statusCode: 401);
}

// ---- Auth ----

public record LoginRequest(string? Username, string? Password);

/// <summary>The signed-in user.</summary>
public record UserResponse(string Username, string Role);

// ---- Staff accounts (owner only) ----

public record NewUserRequest(string? Username, string? Password, string? Role);

public record PasswordRequest(string? Password);

public record StaffUserResponse(int Id, string Username, string Role, bool IsActive)
{
    public static StaffUserResponse From(User u) => new(u.Id, u.Username, u.Role, u.IsActive);
}
