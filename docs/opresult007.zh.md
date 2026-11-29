# OPRESULT007 · 禁止将 OpError 作为成功值类型

使用 `OpResult<T>` 时，如果直接充当 `T` 的类型是 `OpError` 或 `OpError?`，C# 分析器会报告错误。规则涵盖类型别名、方法签名和 `Task<OpResult<OpError>>` 等嵌套引用，也适用于生成的 C# 代码。

```csharp
OpError error = OpResults.Err("未找到用户");
var result = OpResults.Ok(error); // Ok(error) 触发 OPRESULT007
```

需要传递错误详情时，直接使用 `OpError`。需要表示操作失败时，以业务数据类型声明结果，直接返回该错误。

```csharp
OpError DescribeFailure() => OpResults.Err("未找到用户");
OpResult<User> FindUser() => DescribeFailure();
```

分析器检查编译器在使用处能确定的类型。例如，若 `Box<T>.Read()` 返回 `OpResult<T>`，则可以构造 `new Box<OpError>()`，在该对象上调用 `Read()` 时才会报错。对于 `OpResults.Ok(error).OnOk(Log).OnErr(Report)` 这样的链式调用，错误指向最先产生非法结果的调用。

开放泛型声明 `OpResult<T>` 以及 `object`、`List<OpError>` 等成功值类型均合法。例如，批量校验操作可以成功返回本次校验发现的错误列表。
