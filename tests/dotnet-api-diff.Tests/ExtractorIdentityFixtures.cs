namespace DotnetApiDiff.Tests.IdentityFixtures
{
    public class Converter
    {
        public T Convert<T>(string s) => default!;

        public string Convert(string s) => s;

        public int this[int i] => i;

        public int this[string s] => 0;

        public string Name { get; set; } = "";
    }

    internal class Hidden
    {
        public class Leaked
        {
            public void M() { }
        }
    }

    namespace Internal.Helpers
    {
        public class Util
        {
        }
    }
}
