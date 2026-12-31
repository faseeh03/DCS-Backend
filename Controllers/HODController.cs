using DCSBackend.Model;
using DCSBackend.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.Remoting.Messaging;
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
        //[HttpGet, Route("overdue-applications/{userId:int}")]
        //public HttpResponseMessage OverdueApplications(
        //    int userId,
        //    string department = "all")
        //{
        //    try
        //    {
        //        if (!HasRole(userId, RoleName))
        //            return NotAllowed();

        //        string deptFilter = (department ?? "all")
        //            .Trim()
        //            .ToLower();

        //        if (deptFilter != "all" &&
        //            !DepartmentRoles.Any(d => d.ToLower() == deptFilter))
        //        {
        //            return Fail(
        //                "Invalid department filter. Use all or a valid department role name."
        //            );
        //        }

        //        DateTime cutoffDate = DateTime.Now.AddDays(-3);

        //        var matchingAppsQuery = db.Clearance_Approvals
        //            .Where(p =>
        //                p.approval_status != null &&
        //                p.approval_status.ToLower() == "pending" &&
        //                p.Clearance_Application != null &&
        //                p.Clearance_Application.application_date <= cutoffDate &&
        //                p.tbl_User_Roles != null &&
        //                DepartmentRoles.Contains(p.tbl_User_Roles.role_name));

        //        if (deptFilter != "all")
        //        {
        //            matchingAppsQuery = matchingAppsQuery
        //                .Where(p =>
        //                    p.tbl_User_Roles.role_name.ToLower() == deptFilter);
        //        }

        //        var apps = matchingAppsQuery
        //            .Select(p => new
        //            {
        //                p.application_id,
        //                p.Clearance_Application.application_date,
        //                p.Clearance_Application.UserLogin.Reg_no,
        //                p.Clearance_Application.UserLogin.FirstName,
        //                p.Clearance_Application.UserLogin.LastName
        //            })
        //            .OrderBy(a => a.application_date)
        //            .ToList();

        //        var applicationIds = apps
        //            .Select(a => a.application_id)
        //            .Distinct()
        //            .ToList();

        //        if (applicationIds.Count == 0)
        //            return Success(new List<PendingApplicationResponse>());

        //        var steps = db.Clearance_Approvals
        //            .Where(p => applicationIds.Contains(p.application_id))
        //            .Select(p => new
        //            {
        //                p.application_id,
        //                Department = p.tbl_User_Roles.role_name,
        //                Decision = p.approval_status,
        //                p.rejection_reason,
        //                p.action_date,
        //                p.role_id
        //            })
        //            .OrderBy(p => p.role_id)
        //            .ToList();

        //        var result = apps
        //            .GroupBy(a => a.application_id)
        //            .Select(group =>
        //            {
        //                var a = group.First();

        //                return new PendingApplicationResponse
        //                {
        //                    ApplicationId = a.application_id,
        //                    RegNo = a.Reg_no,
        //                    StudentName = JoinName(
        //                        a.FirstName,
        //                        null,
        //                        a.LastName
        //                    ),
        //                    SubmittedAt = a.application_date,
        //                    Steps = steps
        //                        .Where(s => s.application_id == a.application_id)
        //                        .Select(s => new StepStatusResponse
        //                        {
        //                            Department = s.Department,
        //                            Decision = s.Decision,
        //                            RejectionReason = s.rejection_reason,
        //                            ActionAt = s.action_date
        //                        })
        //                        .ToList()
        //                };
        //            })
        //            .ToList();

        //        return Success(result);
        //    }
        //    catch (Exception ex)
        //    {
        //        return ServerError(ex);
        //    }
        //}



        // GET api/hod/overdue-applications/{userId}?department=all
        [HttpGet, Route("overdue-applications/{userId:int}")]
        public HttpResponseMessage OverdueApplications(int userId, string department = "all")
        {
            try
            {
                if (!HasRole(userId, RoleName))
                    return NotAllowed();

                string deptFilter = (department ?? "all").Trim().ToLower();

                if (deptFilter != "all" && !DepartmentRoles.Any(d => d.ToLower() == deptFilter))
                    return Fail("Invalid department filter. Use all or a valid department role name.");

                // 1. Har department ke days
                var timeSettings = db.departmentTimeSettings
                    .ToDictionary(t => t.RoleId, t => t.Days);

                // 2. Saari pending rows
                var pending = db.Clearance_Approvals
                    .Where(p => p.approval_status.ToLower() == "pending" &&
                                DepartmentRoles.Contains(p.tbl_User_Roles.role_name) &&
                                (deptFilter == "all" || p.tbl_User_Roles.role_name.ToLower() == deptFilter))
                    .Select(p => new
                    {
                        RoleId = p.tbl_User_Roles.role_id,
                        p.application_id,
                        p.Clearance_Application.application_date,
                        p.Clearance_Application.UserLogin.Reg_no,
                        p.Clearance_Application.UserLogin.FirstName,
                        p.Clearance_Application.UserLogin.LastName
                    })
                    .ToList();

                // 3. Sirf overdue rows (setting na ho to 3 din)
                DateTime now = DateTime.Now;

                var overdue = pending
                    .Where(p => p.application_date <= now.AddDays(
                        -(timeSettings.ContainsKey(p.RoleId) ? timeSettings[p.RoleId] : 3)))
                    .OrderBy(p => p.application_date)
                    .ToList();

                // 4. Response banao (har application sirf ek baar)
                var result = new List<PendingApplicationResponse>();

                foreach (var a in overdue.GroupBy(x => x.application_id).Select(g => g.First()))
                {
                    var steps = db.Clearance_Approvals
                        .Where(s => s.application_id == a.application_id)
                        .OrderBy(s => s.role_id)
                        .Select(s => new StepStatusResponse
                        {
                            Department = s.tbl_User_Roles.role_name,
                            Decision = s.approval_status,
                            RejectionReason = s.rejection_reason,
                            ActionAt = s.action_date
                        })
                        .ToList();

                    result.Add(new PendingApplicationResponse
                    {
                        ApplicationId = a.application_id,
                        RegNo = a.Reg_no,
                        StudentName = JoinName(a.FirstName, null, a.LastName),
                        SubmittedAt = a.application_date,
                        Steps = steps
                    });
                }

                return Success(result);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }


        // GET api/hod/summary
        [HttpGet, Route("summary")]
        
        public HttpResponseMessage GetSummary()
        {
            try
            {
                var totalApp = db.Clearance_Application.Count();

                if (totalApp == null)
                    return NotFoundMessage("Application not found.");

                var datacellApproved = db.Clearance_Approvals.Where(d => d.role_id == 4 && d.approval_status == "Approved").Count();
                var datacellRejected = db.Clearance_Approvals.Where(d => d.role_id == 4 && d.approval_status == "Rejected").Count();
                var datacellPending = db.Clearance_Approvals.Where(d => d.role_id == 4 && d.approval_status == "Pending").Count();

                var cafeteriaApproved = db.Clearance_Approvals.Where(d => d.role_id == 5 && d.approval_status == "Approved").Count();
                var cafeteriaRejected = db.Clearance_Approvals.Where(d => d.role_id == 5 && d.approval_status == "Rejected").Count();
                var cafeteriaPending = db.Clearance_Approvals.Where(d => d.role_id == 5 && d.approval_status == "Pending").Count();

                var stationeryApproved = db.Clearance_Approvals.Where(d => d.role_id == 6 && d.approval_status == "Approved").Count();
                var stationeryRejected = db.Clearance_Approvals.Where(d => d.role_id == 6 && d.approval_status == "Rejected").Count();
                var stationeryPending = db.Clearance_Approvals.Where(d => d.role_id == 6 && d.approval_status == "Pending").Count();

                var accountsApproved = db.Clearance_Approvals.Where(d => d.role_id == 7 && d.approval_status == "Approved").Count();
                var accountsRejected = db.Clearance_Approvals.Where(d => d.role_id == 7 && d.approval_status == "Rejected").Count();
                var accountsPending = db.Clearance_Approvals.Where(d => d.role_id == 7 && d.approval_status == "Pending").Count();

                var libraryApproved = db.Clearance_Approvals.Where(d => d.role_id == 8 && d.approval_status == "Approved").Count();
                var libraryRejected = db.Clearance_Approvals.Where(d => d.role_id == 8 && d.approval_status == "Rejected").Count();
                var libraryPending = db.Clearance_Approvals.Where(d => d.role_id == 8 && d.approval_status == "Pending").Count();

                var supervisorApproved = db.Clearance_Approvals.Where(d => d.role_id == 9 && d.approval_status == "Approved").Count();
                var supervisorRejected = db.Clearance_Approvals.Where(d => d.role_id == 9 && d.approval_status == "Rejected").Count();
                var supervisorPending = db.Clearance_Approvals.Where(d => d.role_id == 9 && d.approval_status == "Pending").Count();

                var response = new SummaryResponce
                {
                    TotalApplications = totalApp,
                    DatacellApproved = datacellApproved,
                    DatacellRejected = datacellRejected,
                    DatacellPending = datacellPending,

                    CafeteriaApproved = cafeteriaApproved,
                    CafeteriaPending = cafeteriaPending,
                    CafeteriaRejected = cafeteriaRejected,

                    StationeryApproved = stationeryApproved,
                    StationeryPending = stationeryPending,
                    StationeryRejected = stationeryRejected,

                    AccountsApproved = accountsApproved,
                    AccountsRejected = accountsRejected,
                    AccountsPending = accountsPending,

                    LibraryApproved = libraryApproved,
                    LibraryRejected = libraryRejected,
                    LibraryPending = libraryPending,

                    SupervisorApproved = supervisorApproved,
                    SupervisorRejected = supervisorRejected,
                    SupervisorPending = supervisorPending,

                };

                return Success(response);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }


        [HttpPut]
        [Route("AddTimeSetting")]
        public HttpResponseMessage AddTimeSetting(departmentTimeSetting model)
        {
            try
            {
                var data = db.departmentTimeSettings.FirstOrDefault(e=> e.RoleId == model.RoleId);
                data.Days= model.Days;
                              
                db.SaveChanges();

                return Success("Time setting added successfully.");
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }

        [HttpGet]
        [Route("GetTimeSetting")]
        public HttpResponseMessage GetTimeSetting()
        {
            try
            {
                var response = db.departmentTimeSettings
                    .Select(x => new
                    {
                        x.RoleId,
                        x.role_name,
                        x.Days
                    })
                    .ToList();

                return Success(response);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }


        private static string NormalizeDepartment(string department)
        {
            string name = (department ?? "all").Trim().ToLower();
            return name == "library" ? "librarian" : name;
        }


        // GET api/hod/GetDepartmentAlerts/{userId}
        [HttpGet, Route("GetDepartmentAlert/{userId:int}")]
        public HttpResponseMessage GetDepartmentAlerts(int userId)
        {
            try
            {

                if (!HasRole(userId, RoleName))
                    return NotAllowed();

                var result = db.departmentAlerts
                    .OrderByDescending(a => a.sentDate)
                    .Select(a => new DepartmentAlertResponse
                    {
                        RoleId = a.roleId,
                        Department = a.tbl_User_Roles.role_name,
                        Alert = a.alert,
                        SentDate = a.sentDate
                    })
                    .ToList();

                return Success(result);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }

        // POST api/hod/SaveDepartmentAlert/{userId}
        [HttpPost, Route("SaveDepartmentAlert/{userId:int}")]
        
        public HttpResponseMessage SaveDepartmentAlert(int userId, DepartmentAlertRequest request)
        {
            try
            {
                if (!HasRole(userId, RoleName))
                    return NotAllowed();

                if (request == null || string.IsNullOrWhiteSpace(request.Department))
                    return Fail("Department name is required.");

                string name = request.Department.Trim().ToLower();

                var role = db.tbl_User_Roles
                    .FirstOrDefault(r => r.role_name.ToLower() == name);

                if (role == null || !DepartmentRoles.Contains(role.role_name))
                    return Fail("Invalid department.");

                var row = new departmentAlert
                {
                    roleId = role.role_id,
                    alert = request.Alert,
                    sentDate = DateTime.Now
                };

                db.departmentAlerts.Add(row);
                db.SaveChanges();

                return Success(new DepartmentAlertResponse
                {
                    RoleId = role.role_id,
                    Department = role.role_name,
                    Alert = row.alert,
                    SentDate = row.sentDate
                });
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }
    }
}