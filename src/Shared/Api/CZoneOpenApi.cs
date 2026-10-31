using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CZone.Hosting;

public sealed class CZoneOpenApi : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = context.ApplicationServices.GetRequiredService<IHostEnvironment>().ApplicationName;
        document.Info.Version = "v1";
        document.Info.Description = "Local CZone API. Human staff tokens and Orders machine tokens have separate policies. Use HTTPS; never store a token in browser storage.";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["Bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT (RS256)" }
        };
        foreach (var description in context.DescriptionGroups.SelectMany(group => group.Items))
        {
            if (!document.Paths.TryGetValue("/" + description.RelativePath, out var path) || path.Operations is null ||
                !path.Operations.TryGetValue(new HttpMethod(description.HttpMethod!), out var operation)) continue;
            var metadata = description.ActionDescriptor.EndpointMetadata;
            if (!metadata.OfType<IAllowAnonymous>().Any() && metadata.OfType<IAuthorizeData>().Any())
            {
                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] });
                operation.Description = "Required policies: " + string.Join(", ", metadata.OfType<IAuthorizeData>().Select(item => item.Policy ?? item.Roles ?? "authenticated staff"));
            }
            operation.Responses ??= new OpenApiResponses();
            foreach (var code in new[] { "400", "401", "403", "409", "412", "429", "503" })
                operation.Responses.TryAdd(code, new OpenApiResponse { Description = "ProblemDetails with safe code and traceId; no credentials or SQL text." });
            if (((description.HttpMethod is "PUT" or "DELETE") && description.RelativePath?.Contains("/internal/", StringComparison.Ordinal) != true) || (description.RelativePath?.EndsWith("/image", StringComparison.Ordinal) == true && description.HttpMethod == "POST"))
                AddHeader(operation, "If-Match", "Required strong ETag (quoted base64 rowversion); stale edits/deletes return 412.");
            if (description.RelativePath?.EndsWith("/stock-adjustments", StringComparison.Ordinal) == true ||
                description.RelativePath?.EndsWith("/payments", StringComparison.Ordinal) == true ||
                (description.HttpMethod == "POST" && description.RelativePath == "api/v1/orders"))
                AddHeader(operation, "Idempotency-Key", "Required UUID, scoped to the staff user; replay the same key/payload after uncertainty.");
        }
        return Task.CompletedTask;
    }
    private static void AddHeader(OpenApiOperation operation, string name, string description)
    {
        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter { Name = name, In = ParameterLocation.Header, Required = true,
            Description = description, Schema = new OpenApiSchema { Type = JsonSchemaType.String } });
    }
}
