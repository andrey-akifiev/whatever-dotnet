using Microsoft.Extensions.DependencyInjection;

using WhateverDotNet.Reports.Parser.Abstractions;

namespace WhateverDotNet.Reports.Parser.CSharp;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCSharpTestResultsParser(
        this IServiceCollection services,
        TestLogParserOptions? testLogParserOptions = null)
    {
        services.AddSingleton<ITestResultsParser>(_ => new CSharpParser(testLogParserOptions));
        return services;
    }
}