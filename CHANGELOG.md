# Release notes

## Unreleased

- **Source compatibility.** Upgrading the NuGet package causes existing C# declarations or calls that use or infer `OpResult<OpError>` or `OpResult<OpError?>` to fail a default build with OPRESULT007. This includes generated C#. Use `OpError` directly for error details, or return it as a failed `OpResult` or `OpResult<T>` with the operation’s business success type. [Rule and examples](docs/opresult007.md)
