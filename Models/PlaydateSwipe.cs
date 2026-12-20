using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

/// <summary>
/// Records a swipe action (Pass or Like) from one pet passport to another pet passport
/// in the Playdate Matcher discovery deck.
/// </summary>
public class PlaydateSwipe
{
    [Key]
    public long Id { get; set; }

    public long FromPetId { get; set; }
    public long ToPetId { get; set; }

    /// <summary>True = Swiped Right (Like / Interested in playdate); False = Swiped Left (Pass).</summary>
    public bool IsLike { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public PetPassport? FromPet { get; set; }
    public PetPassport? ToPet { get; set; }
}
