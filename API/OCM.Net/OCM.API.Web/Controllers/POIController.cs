using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.Json.Serialization;
using OCM.API.Common;
using OCM.API.Common.Model;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace OCM.API.Web.Standard.Controllers
{
    [ApiController]
    [Route("/v4/[controller]")]

    public class POIController : ControllerBase
    {
        private readonly ILogger _logger;

        public POIController(ILogger<POIController> logger)
        {
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {

            // use custom query string parsing for compatibility
            var filter = new APIRequestParams();

            //set defaults
            var paramList = new NullSafeDictionary<string, string>();
            foreach (var k in Request.Query.Keys)
            {
                paramList.Add(k.ToLower(), Request.Query[k]);
            }

            filter.ParseParameters(filter, paramList);

            if (string.IsNullOrEmpty(filter.APIKey))
            {
                if (Request.Headers.ContainsKey("X-API-Key"))
                {
                    filter.APIKey = Request.Headers["X-API-Key"];
                }
            }

            var api = new POIManager();

            var list = api.GetPOIList(filter);

            var options = new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
            string jsonString = JsonSerializer.Serialize(list, options);

            return new OkObjectResult(jsonString);


        }

        [HttpGet]
        [Route("/v4/share/{id}")]
        public async Task<ContentResult> Share(int id)
        {

            // use custom query string parsing for compatibility

            var api = new POIManager();


            var poi = await api.GetFullDetails(id);

            if (poi != null)
            {
                var content = $"<meta http-equiv='refresh' content = '0;url=https://openchargemap.org/poi/details/{poi.ID}' />";

                // only show content which has been published, the location page decides what to show for anything else
                if (poi.SubmissionStatusTypeID != (int)StandardSubmissionStatusTypes.Submitted_Published && poi.SubmissionStatusTypeID != (int)StandardSubmissionStatusTypes.Imported_Published)
                {
                    return base.Content(content, "text/html");
                }

                var title = WebUtility.HtmlEncode(poi.AddressInfo.Title);

                content += $"<meta property='og: title' content='{title} - OCM-{poi.ID}'>";

                if (poi.MediaItems != null && poi.MediaItems.Any())
                {
                    content += $"<meta property = 'og:image' content = '{WebUtility.HtmlEncode(poi.MediaItems[0].ItemThumbnailURL)}' >";
                }

                content += $"<h1>{title} - OCM-{poi.ID}</h1>";

                return base.Content(content, "text/html");

            }


            return base.Content("The location you have linked to does not currently exist. Please check your link and try again.", "text/html");
        }
    }
}
