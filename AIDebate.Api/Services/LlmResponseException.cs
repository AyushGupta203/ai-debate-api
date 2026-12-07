namespace AIDebate.Api.Services;

public class LlmResponseException : Exception
{
    public LlmResponseException(string message)
        : base(message)
    {
    }
}