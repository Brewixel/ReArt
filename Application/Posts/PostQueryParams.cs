#nullable enable

namespace Application.Posts;

public enum PostSort
{
	Newest
}

public class PostQueryParams
{
	public int PageSize { get; set; } = 20;
	public PostSort Sort { get; set; } = PostSort.Newest;
	public string? Cursor { get; set; }
}
