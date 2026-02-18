using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Services
{
    public class DevSMSSender : ISmsSender
    {
        private readonly ILogger<DevSMSSender> _logger;
        public DevSMSSender(ILogger<DevSMSSender> logger) => _logger = logger;

        public Task SendAsync(string phoneNumber, string message)
        {
            _logger.LogWarning("DEV SMS to {Phone}: {Message}", phoneNumber, message);
            return Task.CompletedTask;
        }
    }
}
