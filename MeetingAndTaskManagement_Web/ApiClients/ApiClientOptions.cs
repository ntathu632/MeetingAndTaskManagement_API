using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    public class ApiClientOptions
    {
        public const string SectionName = "Api";

        [Required]
        public string BaseUrl { get; set; } = string.Empty;
    }
}
