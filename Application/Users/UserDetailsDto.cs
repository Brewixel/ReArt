using Application.Images;
using Domain;

namespace Application.Users
{
	public class UserDetailsDto
	{
		public string Id { get; set; }
		public string DisplayName { get; set; }
		public DateTime CreatedAt { get; set; }
		public ImageDto Image { get; set; }
		public string Email { get; set; }
		public string Bio { get; set; }
	}
}
