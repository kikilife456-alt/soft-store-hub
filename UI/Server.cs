using System;

namespace FiveMLauncher
{
    public class Server
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Ip { get; set; }
        public string Build { get; set; }
        public string PureMode { get; set; } // "None", "1", "2"
        public string PoolSizesIncrease { get; set; }
        public string LogoUrl { get; set; }
        public string Notes { get; set; }

        // Runtime stats (cached in memory)
        public int Clients { get; set; }
        public int MaxClients { get; set; }
        public int Ping { get; set; }
        public bool IsOnline { get; set; }
        public bool IsQuerying { get; set; }

        public Server()
        {
            Id = Guid.NewGuid().ToString();
            Name = "";
            Ip = "";
            Build = "";
            PureMode = "";
            PoolSizesIncrease = "";
            LogoUrl = "";
            Notes = "";

            Clients = -1;
            MaxClients = -1;
            Ping = -1;
            IsOnline = false;
            IsQuerying = false;
        }
    }
}
