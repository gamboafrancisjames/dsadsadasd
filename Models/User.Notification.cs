using System.Collections.Generic;

namespace ApungLourdesWebApi.Models;

public partial class User
{
    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
