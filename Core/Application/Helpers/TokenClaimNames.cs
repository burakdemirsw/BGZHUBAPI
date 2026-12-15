namespace Application.Helpers
{
    /// <summary>Token'a eklenen, standart olmayan alanların adları.</summary>
    public static class TokenClaimNames
    {
        /// <summary>Token'ın ait olduğu oturum; client da okur (<c>session-end.service.ts</c>).</summary>
        public const string SessionId = "session_id";
    }
}
