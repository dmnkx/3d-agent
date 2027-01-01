namespace Alice.Presentation
{
    public sealed class P0Options
    {
        public string VrmPath { get; private set; }
        public bool SelfTest { get; private set; }
        public int RoundTrips { get; private set; } = 20;

        public static P0Options Parse(string[] args)
        {
            var options = new P0Options();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "-p0-selftest") options.SelfTest = true;
                else if (args[i] == "-p0-trips" && i + 1 < args.Length) options.RoundTrips = int.Parse(args[++i]);
                else if (args[i] == "-vrm" && i + 1 < args.Length) options.VrmPath = args[++i];
            }

            return options;
        }
    }
}
