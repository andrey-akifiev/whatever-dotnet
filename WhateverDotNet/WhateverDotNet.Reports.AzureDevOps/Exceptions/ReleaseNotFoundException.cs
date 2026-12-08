namespace WhateverDotNet.Reporting.AzureDevOps.Exceptions;

public class ReleaseNotFoundException(string releaseName)
    : Exception($"Release '{releaseName}' not found.");