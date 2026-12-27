using System.ComponentModel.DataAnnotations;

namespace OCM.Web.Models
{
    /// <summary>
    /// Confirmation and options submitted when a user deletes their own account, or an administrator deletes it for them
    /// </summary>
    public class AccountDeletionModel
    {
        [Display(Name = "Remove all submitted photos")]
        public bool RemovePhotos { get; set; }

        [Display(Name = "Remove all submitted comments")]
        public bool RemoveComments { get; set; }

        [Display(Name = "I understand that this can't be undone")]
        public bool IsConfirmed { get; set; }

        public int PhotoCount { get; set; }

        public int CommentCount { get; set; }
    }
}
