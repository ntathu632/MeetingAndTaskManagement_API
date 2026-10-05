namespace MeetingAndTaskManagement_Web.ApiClients
{
    public class ApiException : Exception
    {
        public ApiException(ApiProblem problem)
            : base($"{problem.Status} {problem.Code}")
        {
            Problem = problem;
        }

        public ApiProblem Problem { get; }
        public int Status => Problem.Status;
        public string Code => Problem.Code;
    }
}
