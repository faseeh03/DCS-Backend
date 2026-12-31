using System;
using System.Linq;
using System.Net.Http;
using System.Web.Http;

namespace DCSBackend.Controllers
{
    [RoutePrefix("api/alerts")]
    public class AlertsController : BaseController
    {
        private static readonly string[] Departments =
            { "Datacell", "Cafeteria", "Stationery", "Accounts", "Librarian", "Supervisor" };

        [HttpGet, Route("{userId:int}")]
        public HttpResponseMessage GetMyAlerts(int userId)
        {
            try
            {
                string dept = Departments.FirstOrDefault(d => HasRole(userId, d));
                if (dept == null) return NotAllowed();

                var alerts = db.departmentAlerts
                    .Where(a => a.tbl_User_Roles.role_name == dept)
                    .OrderByDescending(a => a.sentDate)
                    .Select(a => new
                    {
                        alertId = a.alertId,
                        message = a.alert,
                        sentDate = a.sentDate,
                        isRead = a.isRead
                    })
                    .ToList();

                return Success(alerts);
            }
            catch (Exception ex) { return ServerError(ex); }
        }

        [HttpPut, Route("mark-read/{userId:int}")]
        public HttpResponseMessage MarkRead(int userId)
        {
            try
            {
                string dept = Departments.FirstOrDefault(d => HasRole(userId, d));
                if (dept == null) return NotAllowed();

                var unread = db.departmentAlerts
                    .Where(a => a.tbl_User_Roles.role_name == dept && !a.isRead)
                    .ToList();

                foreach (var a in unread) a.isRead = true;
                db.SaveChanges();

                return Success("Alerts marked as read.");
            }
            catch (Exception ex) { return ServerError(ex); }
        }
    }
}