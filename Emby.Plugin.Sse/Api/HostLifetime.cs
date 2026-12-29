using System.Linq;
using System.Reflection;
using System.Threading;
using MediaBrowser.Model.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Emby.Plugin.Sse.Api
{
    public static class HostLifetime
    {
        // Emby's SDK has no early signal for a SIGTERM: IApplicationHost.IsShuttingDown only covers
        // its own restart and shutdown commands. ASP.NET's lifetime covers all of them, but Emby's
        // request keeps the HttpContext that leads to it in a private field.
        public static CancellationToken GetStoppingToken(object request, ILogger logger)
        {
            var context = request.GetType()
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Where(f => typeof(HttpContext).IsAssignableFrom(f.FieldType))
                .Select(f => (HttpContext?)f.GetValue(request))
                .FirstOrDefault();
            var lifetime = context?.RequestServices?.GetService(typeof(IHostApplicationLifetime)) as IHostApplicationLifetime;
            if (lifetime == null)
            {
                logger.Warn("Emby's shutdown signal was not found on {0}, open event streams will delay shutdown by 30 seconds", request.GetType().Name);
                return CancellationToken.None;
            }

            return lifetime.ApplicationStopping;
        }
    }
}
