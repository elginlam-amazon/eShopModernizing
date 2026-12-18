using Microsoft.AspNetCore.Mvc;

namespace eShopLegacyMVC.Controllers
{
    // Renders Views/Shared/Error.cshtml for unhandled exceptions, as the MVC 5 HandleErrorAttribute did.
    public class ErrorController : Controller
    {
        [Route("Error")]
        public ActionResult Index()
        {
            return View("Error");
        }
    }
}
