using DCSBackend.Model;
using DCSBackend.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Web.Http;

namespace DCSBackend.Controllers
{
    [RoutePrefix("api/hod")]
    public class HodController : BaseController
    {
        private const string RoleName = "HOD";

        private static readonly string[] DepartmentRoles =
        {
            "Datacell",
            "Cafeteria",
            "Stationery",
            "Accounts",
            "Librarian",
            "Supervisor"
        };

        // GET api/hod/overdue-applications/{userId}?department=all
        [HttpGet, Route("overdue-applications/{userId:int}")]
        public HttpResponseMessage OverdueApplications(
            int userId,
            string department = "all")
        {
            try
            {
                if (!HasRole(userId, RoleName))
                    return NotAllowed();

                string deptFilter = (department ?? "all")
                    .Trim()
                    .ToLower();

                if (deptFilter != "all" &&
                    !DepartmentRoles.Any(d => d.ToLower() == deptFilter))
                {
                    return Fail(
                        "Invalid department filter. Use all or a valid department role name."
                    );
                }

                DateTime cutoffDate = DateTime.Now.AddDays(-3);

                var matchingAppsQuery = db.Clearance_Approvals
                    .Where(p =>
                        p.approval_status != null &&
                        p.approval_status.ToLower() == "pending" &&
                        p.Clearance_Application != null &&
                        p.Clearance_Application.application_date <= cutoffDate &&
                        p.tbl_User_Roles != null &&
                        DepartmentRoles.Contains(p.tbl_User_Roles.role_name));

                if (deptFilter != "all")
                {
                    matchingAppsQuery = matchingAppsQuery
                        .Where(p =>
                            p.tbl_User_Roles.role_name.ToLower() == deptFilter);
                }

                var apps = matchingAppsQuery
                    .Select(p => new
                    {
                        p.application_id,
                        p.Clearance_Application.application_date,
                        p.Clearance_Application.UserLogin.Reg_no,
                        p.Clearance_Application.UserLogin.FirstName,
                        p.Clearance_Application.UserLogin.LastName
                    })
                    .OrderBy(a => a.application_date)
                    .ToList();

                var applicationIds = apps
                    .Select(a => a.application_id)
                    .Distinct()
                    .ToList();

                if (applicationIds.Count == 0)
                    return Success(new List<PendingApplicationResponse>());

                var steps = db.Clearance_Approvals
                    .Where(p => applicationIds.Contains(p.application_id))
                    .Select(p => new
                    {
                        p.application_id,
                        Department = p.tbl_User_Roles.role_name,
                        Decision = p.approval_status,
                        p.rejection_reason,
                        p.action_date,
                        p.role_id
                    })
                    .OrderBy(p => p.role_id)
                    .ToList();

                var result = apps
                    .GroupBy(a => a.application_id)
                    .Select(group =>
                    {
                        var a = group.First();

                        return new PendingApplicationResponse
                        {
                            ApplicationId = a.application_id,
                            RegNo = a.Reg_no,
                            StudentName = JoinName(
                                a.FirstName,
                                null,
                                a.LastName
                            ),
                            SubmittedAt = a.application_date,
                            Steps = steps
                                .Where(s => s.application_id == a.application_id)
                                .Select(s => new StepStatusResponse
                                {
                                    Department = s.Department,
                                    Decision = s.Decision,
                                    RejectionReason = s.rejection_reason,
                                    ActionAt = s.action_date
                                })
                                .ToList()
                        };
                    })
                    .ToList();

                return Success(result);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }
    }
}