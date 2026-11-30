using System.Text.RegularExpressions;
using Sparrow.Api.Domain;
using Sparrow.Api.Services;

namespace Sparrow.Api.Contracts;

/// <summary>
/// Turns raw requests into validated input. Errors are keyed by the JSON field name
/// so the frontend can show each message next to the right input.
/// </summary>
public static partial class Validation
{
    [GeneratedRegex("^[A-Za-z0-9-]{1,32}$")]
    private static partial Regex SkuPattern();

    public static Dictionary<string, string> ValidateItem(ItemRequest? request, bool isCreate, out ItemInput input)
    {
        var errors = new Dictionary<string, string>();
        var r = request ?? new ItemRequest(null, null, null, null, null, null, null);

        var sku = Text(r.Sku, "sku", min: 1, max: 32, errors);
        if (!errors.ContainsKey("sku") && !SkuPattern().IsMatch(sku))
        {
            errors["sku"] = "sku may only contain letters, numbers and dashes";
        }

        var name = Text(r.Name, "name", min: 1, max: 100, errors);
        var location = r.Location is null ? "" : Text(r.Location, "location", min: 0, max: 40, errors);

        if (r.Category is null || !Categories.All.Contains(r.Category))
        {
            errors["category"] = $"category must be one of: {string.Join(", ", Categories.All)}";
        }

        var priceCents = Number(r.PriceCents, "priceCents", min: 0, max: 10_000_000, errors);
        var reorderLevel = Number(r.ReorderLevel, "reorderLevel", min: 0, max: 10_000, errors);

        // Quantity is only accepted when creating; afterwards it changes through stock movements.
        var quantity = isCreate && r.Quantity is not null
            ? Number(r.Quantity, "quantity", min: 0, max: 100_000, errors)
            : 0;

        input = new ItemInput(sku, name, r.Category ?? "", location, priceCents, reorderLevel, quantity);
        return errors;
    }

    /// <summary>
    /// RECEIVE and SELL take a positive amount. ADJUST takes the counted quantity
    /// (what is physically on the shelf) and requires a reason.
    /// </summary>
    public static Dictionary<string, string> ValidateMovement(
        MovementRequest? request, out string type, out int quantity, out string note)
    {
        var errors = new Dictionary<string, string>();
        var r = request ?? new MovementRequest(null, null, null);

        type = r.Type ?? "";
        if (!MovementTypes.All.Contains(type))
        {
            errors["type"] = $"type must be one of: {string.Join(", ", MovementTypes.All)}";
        }

        var isAdjust = type == MovementTypes.Adjust;
        quantity = Number(r.Quantity, "quantity", min: isAdjust ? 0 : 1, max: 100_000, errors);

        note = r.Note is null ? "" : Text(r.Note, "note", min: 0, max: 200, errors);
        if (isAdjust && !errors.ContainsKey("note") && note.Length == 0)
        {
            errors["note"] = "note is required for a stock count adjustment";
        }

        return errors;
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{3,50}$")]
    private static partial Regex UsernamePattern();

    public static Dictionary<string, string> ValidateNewUser(NewUserRequest? request)
    {
        var errors = new Dictionary<string, string>();
        var username = request?.Username?.Trim() ?? "";
        if (!UsernamePattern().IsMatch(username))
        {
            errors["username"] = "username must be 3-50 letters, numbers, dots, dashes or underscores";
        }
        if (request?.Role is null || !Roles.All.Contains(request.Role))
        {
            errors["role"] = $"role must be one of: {string.Join(", ", Roles.All)}";
        }
        ValidatePassword(request?.Password, errors);
        return errors;
    }

    public static void ValidatePassword(string? password, Dictionary<string, string> errors)
    {
        if (password is null || password.Length < 6)
        {
            errors["password"] = "password must be at least 6 characters";
        }
        else if (password.Length > 100)
        {
            errors["password"] = "password must be 100 characters or fewer";
        }
    }

    private static string Text(string? value, string field, int min, int max, Dictionary<string, string> errors)
    {
        var trimmed = value?.Trim() ?? "";
        if (value is null || trimmed.Length < min)
        {
            errors[field] = $"{field} is required";
        }
        else if (trimmed.Length > max)
        {
            errors[field] = $"{field} must be {max} characters or fewer";
        }
        return trimmed;
    }

    private static int Number(int? value, string field, int min, int max, Dictionary<string, string> errors)
    {
        if (value is null)
        {
            errors[field] = $"{field} must be a whole number";
            return 0;
        }
        if (value < min || value > max)
        {
            errors[field] = $"{field} must be between {min} and {max}";
        }
        return value.Value;
    }
}
