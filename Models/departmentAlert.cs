

namespace DCSBackend.Models
{
    using System;
    using System.Collections.Generic;
    
    public partial class departmentAlert
    {
        public int alertId { get; set; }
        public int roleId { get; set; }
        public string alert { get; set; }
        public System.DateTime sentDate { get; set; }
        public bool isRead { get; set; }
    
        public virtual tbl_User_Roles tbl_User_Roles { get; set; }
    }
}
