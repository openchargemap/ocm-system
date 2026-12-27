using System;
using System.IO;
using System.Linq;

namespace OCM.Import.Misc
{
    /// <summary>
    /// Builds the paths of the working files an import writes. Provider names can come from a user submitted
    /// feed, so they must never be able to choose which folder a file is written to.
    /// </summary>
    public static class ImportFilePath
    {
        // fixed rather than Path.GetInvalidFileNameChars, which only covers / and null on Linux
        private static readonly char[] UnsafeCharacters = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };

        /// <summary>
        /// True if a name can be used as part of a file name without changing which folder it refers to.
        /// </summary>
        public static bool IsSafeName(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && !name.Contains("..", StringComparison.Ordinal)
                && !name.Any(IsUnsafeCharacter);
        }

        /// <summary>
        /// Path of a file directly inside the given folder, with any unsafe characters in the name replaced.
        /// </summary>
        public static string Build(string folder, string fileName)
        {
            var safeName = new string((fileName ?? string.Empty).Select(c => IsUnsafeCharacter(c) ? '_' : c).ToArray());

            if (string.IsNullOrWhiteSpace(safeName.Trim('.', ' ')))
            {
                throw new ArgumentException("A file name is required.", nameof(fileName));
            }

            return Path.Combine(folder, safeName);
        }

        private static bool IsUnsafeCharacter(char c)
        {
            return char.IsControl(c) || UnsafeCharacters.Contains(c);
        }
    }
}
