using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations.Schema;

namespace StudyFlow.Models;

public class StudySessionParticipant
{
    public int Id { get; set; }

    public required virtual StudySession Session { get; set; }

    // Foreign key to ASP.NET Identity user
    public string UserId { get; set; } = string.Empty;

    // Navigation property to the user
    [ForeignKey(nameof(UserId))]
    public virtual IdentityUser? User { get; set; }

    public bool IsHost { get; set; } = false;
}



















// namespace StudyFlow.Models;
// public class StudySessionParticipant
// {

//     //Organizes participants of a study session, linking to session and keeping track of users. 
//     public int Id {get; set;}
//     public required virtual StudySession Session {get; set;}
//     public string UserId {get; set;} = string.Empty;

//     public bool IsHost {get; set;} = false; 

// }