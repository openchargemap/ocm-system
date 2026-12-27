using System.ComponentModel.DataAnnotations;

namespace OCM.Web.Models
{
    /// <summary>
    /// Confirmation and options submitted by a user who is deleting their own account
    /// </summary>
    public class AccountDeletionModel
    {
        [Display(Name = "Remove all photos I have submitted")]
        public bool RemovePhotos { get; set; }

        [Display(Name = "Remove all comments I have submitted")]
        public bool RemoveComments { get; set; }

        [Display(Name = "I understand that this can't be undone")]
        public bool IsConfirmed { get; set; }

        public int PhotoCount { get; set; }

        public int CommentCount { get; set; }
    }
}
