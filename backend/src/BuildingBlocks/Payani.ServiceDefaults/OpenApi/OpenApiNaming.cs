using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Payani.ServiceDefaults.OpenApi;

/// <summary>
/// Readable names in the OpenAPI documents, so generated clients (NSwag for the Angular admin panel) get
/// clean class, method and enum member names.
/// </summary>
internal static class OpenApiNaming
{
    /// <summary>Short type names: StopResponse, PagedResultOfTripListItem.</summary>
    public static string SchemaId(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var name = type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)];
        return name + "Of" + string.Join("And", type.GetGenericArguments().Select(SchemaId));
    }

    /// <summary>
    /// Operation ids from the HTTP method and the route after /api/{service}: GET /api/trip/admin/stops/{stopId}
    /// becomes getAdminStopsByStopId, POST /api/fleet/owners becomes postOwners.
    /// </summary>
    public static string OperationId(ApiDescription api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var builder = new StringBuilder((api.HttpMethod ?? "get").ToLowerInvariant());
        var segments = (api.RelativePath ?? string.Empty).Split('?')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        var skip = segments.Length > 1 && segments[0] == "api" ? 2 : 0;
        foreach (var segment in segments.Skip(skip))
        {
            if (segment.StartsWith('{'))
            {
                var parameter = segment.Trim('{', '}').Split(':')[0];
                builder.Append("By").Append(Pascal(parameter));
            }
            else
            {
                builder.Append(Pascal(segment));
            }
        }

        return builder.ToString();
    }

    private static string Pascal(string value) =>
        string.Concat(value.Split('-', '_', '.').Where(part => part.Length > 0)
            .Select(part => char.ToUpper(part[0], CultureInfo.InvariantCulture) + part[1..]));
}

/// <summary>Adds x-enumNames (read by NSwag) so numeric enums keep their member names in generated clients.</summary>
internal sealed class EnumNamesSchemaFilter : ISchemaFilter
{
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var type = Nullable.GetUnderlyingType(context.Type) ?? context.Type;
        if (!type.IsEnum || schema is not OpenApiSchema concrete)
        {
            return;
        }

        concrete.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        concrete.Extensions["x-enumNames"] = new JsonNodeExtension(new JsonArray(Enum.GetNames(type).Select(name => (JsonNode)JsonValue.Create(name)!).ToArray()));
    }
}
