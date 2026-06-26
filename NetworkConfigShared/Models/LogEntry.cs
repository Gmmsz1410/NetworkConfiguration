using System;
using System.Collections.Generic;
using System.Text;

namespace NetworkConfigShared.Models
{
    public class LogEntry
    {
        public DateTime Timestamt { get; set; }
        public string Level { get; set; } = "";
        public string Message { get; set; } = "";
    }
}
