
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
    [RoutePrefix("api/student")]
    public class StudentController : BaseController
    {
        private const decimal MinCgpa = 2.50m;

        private static readonly string[] DepartmentRoles =
        {
            "Datacell",
            "Cafeteria",
            "Stationery",
            "Accounts",
            "Librarian",
            "Supervisor"
        };

        
        // GET api/student/me/{userId}

        [HttpGet, Route("me/{userId:int}")]
        public HttpResponseMessage Me(int userId)
        {
            try
            {
                if (!HasRole(userId, "Student"))
                    return NotAllowed();

                var user = db.UserLogins
                    .FirstOrDefault(u => u.LoginId == userId);

                if (user == null || string.IsNullOrWhiteSpace(user.Reg_no))
                    return NotFoundMessage(
                        "No registration number on this account.");

                var student = db.STMTRs
                    .FirstOrDefault(s => s.Reg_No == user.Reg_no);

                if (student == null)
                    return NotFoundMessage(
                        "Student not found in the university database.");

                var response = new StudentInfoResponse
                {
                    RegNo = user.Reg_no,
                    FullName = JoinName(
                        student.St_firstname,
                        student.St_middlename,
                        student.St_lastname),
                    Degree = student.Final_course
                };

                return Success(response);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }

        // Eligibility Helper

        private EligibilityResponse GetEligibility(string regNo)
        {
            var result = new EligibilityResponse
            {
                MinCgpa = MinCgpa
            };

            //Check semester
            var semesterRows = db.Accgpas
                .Where(a => a.REG_NO == regNo)
                .Select(a => a.SemC)
                .ToList();

            int? latestSemester = semesterRows.Count > 0
                ? (int?)semesterRows.Max()
                : null;

            result.LatestSemester = latestSemester;

            bool semesterOk = latestSemester.HasValue &&
                              latestSemester.Value >= 8;

            if (!semesterOk)
            {
                result.Problems.Add(
                    latestSemester.HasValue
                        ? "You are currently in " + latestSemester.Value +
                          "th semester. You cannot apply for degree clearance before completing the 8th semester."
                        : "Semester record not found."
                );
            }

            //Overall CGPA uaing all courses studied
            decimal totalQualityPoints = 0;
            decimal totalCreditHours = 0;

            // get all courses studied by this student
            var studentCourses = db.Crsdtls
                .Where(c => c.REG_NO == regNo)
                .ToList();

            // Get matching course information from CRSMTR
            var courseInformation = db.CRSMTRs.ToList();

            foreach (var course in studentCourses)
            {
                var courseInfo = courseInformation.FirstOrDefault(m =>
                    m.Course_no == course.Course_no &&
                    m.Discipline.Trim() == course.DISCIPLINE.Trim() &&
                    m.SOS.Trim() == course.SOS.Trim()
                );

                if (courseInfo == null ||
                    string.IsNullOrWhiteSpace(courseInfo.Credit_hrs))
                {
                    continue;
                }

                // Extract credit hours from values like 3(2-2)
                string creditText = courseInfo.Credit_hrs.Trim();

                int index = 0;

                while (index < creditText.Length &&
                       char.IsDigit(creditText[index]))
                {
                    index++;
                }

                if (index == 0)
                    continue;

                int creditHours;

                if (!int.TryParse(
                    creditText.Substring(0, index),
                    out creditHours))
                {
                    continue;
                }

                // Add quality points and credit hours
                totalQualityPoints += Convert.ToDecimal(course.Q_points);
                totalCreditHours += creditHours;
            }

            // Calculate overall CGPA
            decimal? cgpa = totalCreditHours > 0
                ? Math.Round(totalQualityPoints / totalCreditHours, 2)
                : (decimal?)null;

            result.Cgpa = cgpa;

            result.CgpaOk = cgpa.HasValue &&
                            cgpa.Value >= MinCgpa;

            if (!cgpa.HasValue)
            {
                result.Problems.Add(
                    "Overall CGPA could not be calculated."
                );
            }
            else if (cgpa.Value < MinCgpa)
            {
                result.Problems.Add(
                    "Your overall CGPA must be at least 2.50."
                );
            }

            // Get student degree and SOS from STMTR
            var student = db.STMTRs.FirstOrDefault(s =>
                s.Reg_No == regNo
            );

            bool studentFound = student != null;

            if (!studentFound)
            {
                result.Problems.Add(
                    "Student academic record not found."
                );
            }

            // Get required courses from CRSMTR
            var requiredCourses = new List<CRSMTR>();

            if (studentFound)
            {
                string degree = student.Final_course;
                string sos = student.SOS == null
                    ? ""
                    : student.SOS.Trim();

                requiredCourses = db.CRSMTRs
                    .Where(c => c.Discipline == degree)
                    .ToList()
                    .Where(c => c.SOS != null &&
                                c.SOS.Trim() == sos)
                    .ToList();
            }

            result.CourseCount = requiredCourses.Count;

            // Check student's course attempts
            var studentAttempts = db.Crsdtls
                .Where(c => c.REG_NO == regNo)
                .ToList();

            foreach (var requiredCourse in requiredCourses)
            {
                var attempts = studentAttempts
                    .Where(c =>
                        c.Course_no == requiredCourse.Course_no &&
                        c.DISCIPLINE == requiredCourse.Discipline &&
                        c.SOS == requiredCourse.SOS
                    )
                    .ToList();

                // check passed courses
                
                bool isPassed = attempts.Any(a =>
                    !string.IsNullOrWhiteSpace(a.Grade) &&
                    !a.Grade.Trim().Equals(
                        "F",
                        StringComparison.OrdinalIgnoreCase
                    )
                );

                result.Courses.Add(new CourseResult
                {
                    CourseNo = requiredCourse.Course_no,
                    Grade = attempts
                        .OrderByDescending(a => a.SEMESTER_NO)
                        .Select(a => a.Grade)
                        .FirstOrDefault(),
                    IsPassed = isPassed
                });

                if (!isPassed)
                {
                    result.NotPassedCount++;
                }
            }

            // Final course eligibility
            result.CoursesOk = result.NotPassedCount == 0;

            if (!result.CoursesOk)
            {
                result.Problems.Add(
                    result.NotPassedCount +
                    " required course(s) have not been passed."
                );
            }

            //  Overall eligibility
            result.IsEligible =
                semesterOk &&
                result.CgpaOk &&
                result.CoursesOk &&
                studentFound;

            return result;
        }


        private void UpdateApplicationStatus(int applicationId)
        {
            var approvals = db.Clearance_Approvals
                .Where(p => p.application_id == applicationId)
                .ToList();

            // check all departments must have a record.
            if (approvals.Count != DepartmentRoles.Length)
            {
                db.Clearance_Application
                    .First(a => a.application_id == applicationId)
                    .application_status = "Pending";

                return;
            }

            bool allApproved = approvals.All(
                p => p.approval_status == "Approved");

            bool allDecided = approvals.All(
                p => p.approval_status == "Approved" ||
                     p.approval_status == "Rejected");

            var app = db.Clearance_Application
                .First(a => a.application_id == applicationId);

            if (allApproved)
                app.application_status = "Completed";
            else if (allDecided &&
                     approvals.Any(p => p.approval_status == "Rejected"))
                app.application_status = "Rejected";
            else
                app.application_status = "Pending";
        }

        // Dashboard eligibility check

        // GET api/student/eligibility/{userId}

        [HttpGet, Route("eligibility/{userId:int}")]
        public HttpResponseMessage Eligibility(int userId)
        {
            try
            {
                if (!HasRole(userId, "Student"))
                    return NotAllowed();

                var user = db.UserLogins
                    .FirstOrDefault(u => u.LoginId == userId);

                if (user == null ||
                    string.IsNullOrWhiteSpace(user.Reg_no))
                    return NotFoundMessage(
                        "Student registration number not found.");

                var result = GetEligibility(user.Reg_no);

                return Success(result);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }

        // POST api/student/apply/{userId}/{department}

        [HttpPost, Route("apply/{userId:int}/{department}")]
        public HttpResponseMessage Apply(int userId, string department)
        {
            return SubmitDepartments(userId, department);
        }


        // POST api/student/apply-all/{userId}

        [HttpPost, Route("apply-all/{userId:int}")]
        public HttpResponseMessage ApplyAll(int userId)
        {
            return SubmitDepartments(userId, null);
        }


        // Common submission method
        private HttpResponseMessage SubmitDepartments(
            int userId,
            string department)
        {
            try
            {
                if (!HasRole(userId, "Student"))
                    return NotAllowed();

                var user = db.UserLogins
                    .FirstOrDefault(u => u.LoginId == userId);

                if (user == null ||
                    string.IsNullOrWhiteSpace(user.Reg_no))
                    return NotFoundMessage(
                        "Student registration number not found.");

                // Backend eligibility check
                var eligibility = GetEligibility(user.Reg_no);

                if (!eligibility.IsEligible)
                {
                    return Fail(
                        "You are not eligible for clearance. " +
                        string.Join(" ", eligibility.Problems));
                }

                var roles = db.tbl_User_Roles
                    .Where(r => DepartmentRoles.Contains(r.role_name))
                    .ToList();

                if (roles.Count != DepartmentRoles.Length)
                    return Fail(
                        "All six department roles must exist in the database.");

                // Select one department or all departments
                List<tbl_User_Roles> selectedRoles;

                if (!string.IsNullOrWhiteSpace(department))
                {
                    var selectedRole = roles.FirstOrDefault(r =>
                        r.role_name.Equals(
                            department,
                            StringComparison.OrdinalIgnoreCase));

                    if (selectedRole == null)
                        return Fail("Invalid department name.");

                    selectedRoles = new List<tbl_User_Roles>
            {
                selectedRole
            };
                }
                else
                {
                    selectedRoles = roles;
                }

                using (var tx = db.Database.BeginTransaction())
                {
                    var application = db.Clearance_Application
                        .FirstOrDefault(a => a.LoginId == userId);

                    // Create one application if it doesn't exist
                    if (application == null)
                    {
                        application = new Clearance_Application
                        {
                            LoginId = userId,
                            application_date = DateTime.Now,
                            application_status = "Pending"
                        };

                        db.Clearance_Application.Add(application);
                        db.SaveChanges();
                    }

                    var existingApprovals = db.Clearance_Approvals
                        .Where(p =>
                            p.application_id == application.application_id)
                        .ToList();

                    var newRoles = selectedRoles
                        .Where(role => !existingApprovals.Any(p =>
                            p.role_id == role.role_id))
                        .ToList();

                    if (newRoles.Count == 0)
                    {
                        return Fail(
                            string.IsNullOrWhiteSpace(department)
                                ? "You have already applied to all departments."
                                : "You have already applied to this department.");
                    }

                    var newApprovals = newRoles.Select(role =>
                        new Clearance_Approvals
                        {
                            application_id = application.application_id,
                            role_id = role.role_id,
                            approval_status = "Pending"
                        }).ToList();

                    db.Clearance_Approvals.AddRange(newApprovals);
                    db.SaveChanges();

                    foreach (var approval in newApprovals)
                    {
                        db.Clearance_Approval_History.Add(
                            new Clearance_Approval_History
                            {
                                approval_id = approval.approval_id,
                                previous_status = null,
                                new_status = "Pending",
                                remarks = "Application submitted",
                                action_by = userId,
                                action_date = DateTime.Now
                            });
                    }

                    UpdateApplicationStatus(application.application_id);

                    db.SaveChanges();
                    tx.Commit();

                    return Success(new
                    {
                        applicationId = application.application_id,
                        message = string.IsNullOrWhiteSpace(department)
                            ? "Application submitted to all remaining departments."
                            : "Application submitted to " + department + "."
                    });
                }
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }


        [HttpGet, Route("application/{userId:int}")]
        public HttpResponseMessage MyApplication(int userId)
        {
            try
            {
                if (!HasRole(userId, "Student"))
                    return NotAllowed();

                string[] departments =
                {
            "Datacell",
            "Cafeteria",
            "Stationery",
            "Accounts",
            "Librarian",
            "Supervisor"
        };

                var roles = db.tbl_User_Roles
                    .Where(r => departments.Contains(r.role_name))
                    .ToList();

                if (roles.Count != departments.Length)
                    return Fail("All six department roles must exist.");

                var app = db.Clearance_Application
                    .FirstOrDefault(a => a.LoginId == userId);

                // Get existing department approvals
                var approvals = app == null
                    ? new List<Clearance_Approvals>()
                    : db.Clearance_Approvals
                        .Where(p => p.application_id == app.application_id)
                        .ToList();

                var steps = roles
                    .OrderBy(r => Array.IndexOf(departments, r.role_name))
                    .Select(role =>
                    {
                        var approval = approvals.FirstOrDefault(
                            p => p.role_id == role.role_id
                        );

                        return new StepStatusResponse
                        {
                            Department = role.role_name,
                            Decision = approval == null
                                ? "Not Applied"
                                : approval.approval_status,
                            RejectionReason = approval?.rejection_reason,
                            ActionAt = approval?.action_date
                        };
                    })
                    .ToList();

                var response = new MyApplicationResponse
                {
                    Applied = app != null,
                    ApplicationId = app?.application_id ?? 0,
                    Status = app?.application_status ?? "Not Applied",
                    SubmittedAt = app?.application_date,
                    CurrentStep = "Multiple Departments",
                    CanResubmit = approvals.Any(
                        p => p.approval_status == "Rejected"
                    ),
                    Steps = steps
                };

                return Success(response);
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }


        // POST api/student/resubmit/{userId}


        [HttpPost, Route("resubmit/{userId:int}")]
        public HttpResponseMessage Resubmit(int userId)
        {
            try
            {
                if (!HasRole(userId, "Student"))
                    return NotAllowed();

                using (var tx = db.Database.BeginTransaction())
                {
                    var app = db.Clearance_Application
                        .FirstOrDefault(a => a.LoginId == userId);

                    if (app == null)
                        return NotFoundMessage(
                            "Application not found.");

                    var rejectedApprovals = db.Clearance_Approvals
                        .Where(p =>
                            p.application_id == app.application_id &&
                            p.approval_status == "Rejected")
                        .ToList();

                    if (rejectedApprovals.Count == 0)
                        return Fail(
                            "There are no rejected departments to resubmit.");

                    DateTime now = DateTime.Now;

                    foreach (var approval in rejectedApprovals)
                    {
                        // Keep previous rejection in history.
                        db.Clearance_Approval_History.Add(
                            new Clearance_Approval_History
                            {
                                approval_id = approval.approval_id,
                                previous_status = "Rejected",
                                new_status = "Pending",
                                remarks = "Student resubmitted",
                                action_by = userId,
                                action_date = now
                            });

                        approval.approval_status = "Pending";
                        approval.rejection_reason = null;
                        approval.action_by = null;
                        approval.action_date = null;
                    }

                    app.application_status = "Pending";

                    db.SaveChanges();
                    tx.Commit();
                }

                return Success(new
                {
                    message = "Rejected departments resubmitted successfully."
                });
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }

        [HttpPut, Route("ResetPassword")]
        public HttpResponseMessage ResetPassword(ResetPasswordRequest request)
        {
            try
            {
                if (request == null ||
                    string.IsNullOrWhiteSpace(request.RegNo) ||
                    string.IsNullOrWhiteSpace(request.OldPassword) ||
                    string.IsNullOrWhiteSpace(request.NewPassword))
                    return Fail("Fill all the fields");

                var user = db.UserLogins.FirstOrDefault(e => e.Reg_no == request.RegNo);
                if (user == null)
                    return NotFoundMessage("User not found");

                if (user.PasswordHash != request.OldPassword)
                    return Fail("Wrong password");

                user.PasswordHash = request.NewPassword;
                db.SaveChanges();

                return Success("Password changed successfully.");
            }
            catch (Exception ex)
            {
                return ServerError(ex);
            }
        }
    }
}
