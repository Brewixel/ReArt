#nullable enable

namespace Application.Core;

public record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor, bool HasNextPage);
