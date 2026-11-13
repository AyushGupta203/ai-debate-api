namespace AIDebate.Api.Services;
public interface IWebSearchService
{
  Task<string> SearchAsync(string query);
}
