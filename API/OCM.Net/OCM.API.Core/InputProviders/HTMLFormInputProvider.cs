using Microsoft.AspNetCore.Http;
using OCM.API.Common;
using OCM.API.Common.Model;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace OCM.API.InputProviders
{
    public class HTMLFormInputProvider : InputProviderBase, IInputProvider
    {
        // image types which can be stored, see MediaItemManager.UploadPOIImageToStorage
        private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".gif" };

        /// <summary>
        /// Name to store an uploaded image under. Nothing except a known extension is taken from the submitted file name, which could otherwise refer to a path outside the upload folder.
        /// </summary>
        /// <param name="submittedFileName"></param>
        /// <returns>generated file name, or null if the file is not a supported image type</returns>
        public static string GetUploadFileName(string submittedFileName)
        {
            var extension = AllowedImageExtensions.FirstOrDefault(e => submittedFileName?.EndsWith(e, StringComparison.OrdinalIgnoreCase) == true);

            return extension == null ? null : Guid.NewGuid().ToString("N") + extension;
        }

        public async Task<ValidationResult> ProcessEquipmentSubmission(HttpContext context)
        {
            return await Task.FromResult(new ValidationResult { IsValid = false, Message = "HTML Input not supported" }); //html input provider no longer supported
        }


        public async Task<bool> ProcessUserCommentSubmission(HttpContext context, Common.Model.UserComment comment)
        {
            //not implemented
            return await Task.FromResult(false);
        }

        public bool ProcessContactUsSubmission(HttpContext context, ref ContactSubmission contactSubmission)
        {
            //not implemented
            return false;
        }

        public async Task<bool> ProcessMediaItemSubmission(string uploadPath, HttpContext context, MediaItem mediaItem, int userId)
        {
            if (context.Request.Form.Files.Count == 0) return false;

            try
            {
                var files = context.Request.Form.Files;
                int chargePointId = int.Parse(context.Request.Form["id"]);
                string comment = context.Request.Form["comment"];
                var tempFiles = new List<string>();

                //reject unsupported files before anything is stored
                if (files.Any(f => f.Length > 0 && GetUploadFileName(f.FileName) == null)) return false;

                foreach (var postedFile in files)
                {

                    if (postedFile != null && postedFile.Length > 0)
                    {
                        string tmpFile = Path.Join(uploadPath, GetUploadFileName(postedFile.FileName));
                        using (var stream = new FileStream(tmpFile, FileMode.CreateNew))
                        {
                            await postedFile.CopyToAsync(stream);
                        }
                        tempFiles.Add(tmpFile);
                    }
                }

                var task = Task.Factory.StartNew(() =>
                {
                    var mediaManager = new MediaItemManager();

                    foreach (var tmpFile in tempFiles)
                    {
                        var photoAdded = mediaManager.AddPOIMediaItem(uploadPath, tmpFile, chargePointId, comment, false, userId);
                    }

                }, TaskCreationOptions.LongRunning);

                return true;

            }
            catch
            {
                return false;
            }

        }
    }
}