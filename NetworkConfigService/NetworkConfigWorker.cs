using System.Runtime.Versioning;

namespace NetworkConfigService
{
    [SupportedOSPlatform("windows")]
    public class NetworkConfigWorker : BackgroundService
    {
        private readonly ILogger<NetworkConfigWorker> _logger;

        public NetworkConfigWorker(ILogger<NetworkConfigWorker> logger)
        {
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation($"NetworkConfigService started at: {DateTimeOffset.Now}");

            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
            }

            _logger.LogInformation($"NetworkConfigService stopping.");
        }


    }
}
