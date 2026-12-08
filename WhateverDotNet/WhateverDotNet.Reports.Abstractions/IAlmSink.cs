namespace WhateverDotNet.Reports.Abstractions;

public interface IAlmSink
{
    public Task SyncTestCasesAsync(
        WhateverTestCaseSpecification testCaseSpecification,
        IEnumerable<WhateverTestCase> testCases,
        CancellationToken cancellationToken = default);
    
    public Task SyncTestResultsAsync(
        IEnumerable<WhateverTestCase> testCases,
        WhateverTestRunSpecification options,
        CancellationToken cancellationToken = default);
}