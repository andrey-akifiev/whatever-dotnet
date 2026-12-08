namespace WhateverDotNet.Reporting.AzureDevOps.Exceptions;

public class ReleaseEnvironmentNotFoundException(string releaseName, string environmentName)
    : Exception($"Environment '{environmentName}' for release '{releaseName}' not found.");