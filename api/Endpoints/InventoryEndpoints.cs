using Sparrow.Api.Contracts;
using Sparrow.Api.Domain;
using Sparrow.Api.Services;

namespace Sparrow.Api.Endpoints;

public static class InventoryEndpoints
{
    public static void MapInventoryApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", () => Results.Ok(new { ok = true }));

        api.MapGet("/categories", () => Categories.All);

        api.MapGet("/items", async (string? search, string? category, bool? lowStock, InventoryService inventory) =>
        {
            var items = await inventory.ListAsync(search, category, lowStock == true);
            return items.Select(ItemResponse.From);
        });

        api.MapPost("/items", async Task<IResult> (ItemRequest? body, InventoryService inventory) =>
        {
            var errors = Validation.ValidateItem(body, isCreate: true, out var input);
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var item = await inventory.CreateAsync(input);
            return Results.Created($"/api/items/{item.Id}", ItemResponse.From(item));
        });

        api.MapGet("/items/{id:int}", async (int id, InventoryService inventory) =>
        {
            var (item, movements) = await inventory.GetAsync(id);
            return new ItemDetailResponse(item, movements);
        });

        api.MapPut("/items/{id:int}", async Task<IResult> (int id, ItemRequest? body, InventoryService inventory) =>
        {
            var errors = Validation.ValidateItem(body, isCreate: false, out var input);
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var item = await inventory.UpdateAsync(id, input);
            return Results.Ok(ItemResponse.From(item));
        });

        api.MapPost("/items/{id:int}/movements", async Task<IResult> (int id, MovementRequest? body, InventoryService inventory) =>
        {
            var errors = Validation.ValidateMovement(body, out var type, out var quantity, out var note);
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            await inventory.RecordMovementAsync(id, type, quantity, note);
            var (item, movements) = await inventory.GetAsync(id);
            return Results.Created($"/api/items/{id}", new ItemDetailResponse(item, movements));
        });

        api.MapGet("/reorder", async (InventoryService inventory) =>
        {
            var items = await inventory.ReorderListAsync();
            return items.Select(i => new ReorderItemResponse(i));
        });

        // Anything else under /api is a JSON 404 (not the React app's index.html).
        api.MapFallback(() => ApiErrors.NotFound("Not found"));
    }
}
