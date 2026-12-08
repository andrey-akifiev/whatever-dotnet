namespace WhateverDotNet.Reporting.AzureDevOps.Exceptions;

public class TestConfigurationNotFoundException(string projectName, string configurationName)
    : Exception(
        $"Test configuration '{configurationName}' was not found in project '{projectName}'. "
        + "Verify the configuration name in your test plan matches ConfigurationName exactly.");
