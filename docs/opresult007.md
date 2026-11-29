# OPRESULT007 · Disallow OpError as a success type

The C# analyzer reports an error when a use of `OpResult<T>` has `OpError` or `OpError?` as its direct success type. This includes type aliases, method signatures and nested types such as `Task<OpResult<OpError>>`. The same rule applies to generated C#.

```csharp
OpError error = OpResults.Err("User not found.");
var result = OpResults.Ok(error); // OPRESULT007 at Ok(error)
```

To pass error details, use `OpError` directly. To return a failed operation, give the result its intended business type and return the error.

```csharp
OpError DescribeFailure() => OpResults.Err("User not found.");
OpResult<User> FindUser() => DescribeFailure();
```

The analyzer checks types the compiler resolves at the use site. For example, if `Box<T>.Read()` returns `OpResult<T>`, constructing `new Box<OpError>()` is valid. Calling `Read()` on that box produces OPRESULT007. In a chain such as `OpResults.Ok(error).OnOk(Log).OnErr(Report)`, the error points to the call that first produced the invalid result.

Open `OpResult<T>` declarations and success types such as `object` and `List<OpError>` are valid. An operation can, for example, successfully return a list of errors found while validating a batch.
