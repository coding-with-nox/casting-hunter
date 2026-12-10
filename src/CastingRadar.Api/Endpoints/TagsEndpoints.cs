using System.Security.Claims;
using CastingRadar.Api.Auth;
using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Api.Endpoints;

public static class TagsEndpoints
{
    public static IEndpointRouteBuilder MapTagsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tags").RequireWriterOnWrites();

        group.MapGet("/", async (TagScope? scope, ISearchTagRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.GetAllAsync(scope, ct)).Select(SearchTagDto.FromEntity)));

        group.MapPost("/", async (CreateSearchTagRequest req, ISearchTagRepository repo, HttpContext http, CancellationToken ct) =>
        {
            if (!SearchTag.TryNormalizeTerm(req.Term, out var term, out var error))
                return Results.BadRequest(error);
            var owner = http.User.FindFirst("sub")?.Value ?? http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (await repo.ExistsAsync(req.Scope, req.Mode, term, owner, ct))
                return Results.Conflict($"Tag '{term}' già presente");
            var tag = SearchTag.Create(req.Scope, req.Mode, term, owner);
            await repo.AddAsync(tag, ct);
            return Results.Created($"/api/tags/{tag.Id}", SearchTagDto.FromEntity(tag));
        });

        group.MapDelete("/{id:int}", async (int id, ISearchTagRepository repo, CancellationToken ct) =>
            await repo.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        return app;
    }
}
