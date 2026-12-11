namespace DotnetApiDiff.Tests.NestedParamFixtures;

public class First
{
    public class Options
    {
    }
}

public class Second
{
    public class Options
    {
        public class Deep
        {
        }
    }
}

public class Dispatcher
{
    public void Run(First.Options o)
    {
    }

    public void Run(Second.Options o)
    {
    }

    public void Walk(Second.Options.Deep d)
    {
    }

    public void Open(System.Environment.SpecialFolder f)
    {
    }

    public void Plain(string s)
    {
    }
}
