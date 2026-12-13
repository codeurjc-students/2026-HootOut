using System.Text.RegularExpressions;

namespace HootOut.Contracts.ServerEmojis
{
    /// <summary>
    /// A custom emoji is written in the content of a message as <c>&lt;:name:id&gt;</c>, like
    /// <c>&lt;:party_owl:0193a3c4-5b6e-7c8d-9e0f-1a2b3c4d5e6f&gt;</c>. The id says which emoji it is;
    /// the name is only shown when the emoji cannot be (deleted, or in a client that does not know it).
    /// </summary>
    public static partial class CustomEmojiTokens
    {
        [GeneratedRegex(@"<:([a-zA-Z0-9_]{2,32}):([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})>")]
        private static partial Regex TokenRegex();

        /// <summary>The ids of the custom emojis of the content, without repetitions, in order of appearance.</summary>
        public static IReadOnlyList<Guid> ParseIds(string? content)
        {
            if (string.IsNullOrEmpty(content) || !content.Contains("<:"))
            {
                return [];
            }

            return TokenRegex().Matches(content)
                .Select(x => Guid.Parse(x.Groups[2].Value))
                .Distinct()
                .ToList();
        }

        public static string Format(string name, Guid id) => $"<:{name}:{id}>";
    }
}
