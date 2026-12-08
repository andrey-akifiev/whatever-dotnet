namespace WhateverDotNet.Reports.Abstractions;

public class WhateverTestRunSpecification(string testRunName)
{
    public string? ConfigurationName { get; set; }
    
    public string? EnvironmentName { get; set; }
    
    public string? ReleaseName { get; set; }
    
    public string TestRunName { get; init; } = testRunName;
    
    public string? TestPlanName { get; set; }
    
    public string? TestSuiteName { get; set; }
}