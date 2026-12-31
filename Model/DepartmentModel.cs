using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace DCSBackend.Model
{
    // body of every reject request:  { "reason": "..." }
    public class RejectRequest
    {
        public string Reason { get; set; }
    }

    // one row in a department's pending list
    public class PendingApplicationResponse
    {
        public int ApplicationId { get; set; }
        public string RegNo { get; set; }
        public string StudentName { get; set; }
        public DateTime SubmittedAt { get; set; }
        public List<StepStatusResponse> Steps { get; set; }
        public string PreviousRejectionReason { get; set; }
    }

    public class SummaryResponce
    {
        public int TotalApplications { get; set; }

        public int DatacellApproved { get; set; }
        public int DatacellRejected { get; set; }
        public int DatacellPending { get; set; }

        public int CafeteriaApproved { get; set; }
        public int CafeteriaRejected { get; set; }
        public int CafeteriaPending { get; set; }

        public int StationeryApproved { get; set; }
        public int StationeryRejected { get; set; }
        public int StationeryPending { get; set; }

        public int AccountsApproved { get; set; }
        public int AccountsRejected { get; set; }
        public int AccountsPending { get; set; }

        public int LibraryApproved { get; set; }
        public int LibraryRejected { get; set; }
        public int LibraryPending { get; set; }

        public int SupervisorApproved { get; set; }
        public int SupervisorRejected { get; set; }
        public int SupervisorPending { get; set; }
    }

    public class DepartmentAlertRequest
    {
        public String Department { get; set; }
        public String Alert { get; set; }
    }

    public class DepartmentAlertResponse
    {
        public int RoleId { get; set; }
        public string Department { get; set; }
        public String Alert { get; set; }

        public DateTime SentDate { get; set; }
    }

}