using System.Collections.Generic;

namespace Net.Code.ADONet.Tests.Unit;

// The data of parameterized tests, in the shape of xUnit's TheoryData: TUnit's MethodDataSource takes the rows, and
// unpacks the tuples into the test's parameters.
public sealed class TheoryData<T> : List<T>;

public sealed class TheoryData<T1, T2> : List<(T1, T2)>
{
    public void Add(T1 first, T2 second) => Add((first, second));
}

public sealed class TheoryData<T1, T2, T3> : List<(T1, T2, T3)>
{
    public void Add(T1 first, T2 second, T3 third) => Add((first, second, third));
}
