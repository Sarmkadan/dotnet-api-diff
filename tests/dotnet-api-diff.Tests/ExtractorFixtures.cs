#pragma warning disable CS0169, CS0649, CS0067, CS0414, IDE0051, IDE0044, CA1822, CA1051

namespace DotnetApiDiff.Tests.ExtractorFixtures
{
    public class Widget
    {
        public Widget() { }

        protected Widget(int size) { }

        public string Name { get; set; } = "";

        public int Count;

        protected int Reserved;

        internal int Hidden;

        private int _secret;

        public event EventHandler? Changed;

        public void Run(string text, int times) { }

        protected virtual void OnRun() { }

        protected internal void Shared() { }

        private protected void Narrow() { }

        internal void Inside() { }

        private void Secret() { }

        public void Fill(int[] data, ref int cursor, out bool done) { done = true; }

        [Obsolete("old")]
        public void Legacy() { }

        public class Options { }

        private class Impl { }
    }

    [Obsolete]
    public class OldWidget { }

    internal class NotApi
    {
        public void M() { }
    }

    public interface IShape
    {
        double Area { get; }
    }

    public enum Color
    {
        Red,
        Green,
    }

    public struct Point
    {
        public int X;
    }

    public static class Extensions
    {
        public static int Twice(this int value) => value * 2;
    }

    namespace Internal
    {
        public class Plumbing { }
    }
}
