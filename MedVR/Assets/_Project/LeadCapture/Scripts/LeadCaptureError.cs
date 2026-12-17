namespace MedTotemGames
{
    /// <summary>Falhas do cadastro que aparecem para o aluno em um pop-up.</summary>
    public enum LeadCaptureError
    {
        None,
        NoInternet,
        ConnectionLost,
        SiteUnavailable,
        Timeout,
        WebViewFailed
    }
}
