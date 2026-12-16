# OpResult

[English](https://github.com/RokyZevon/OpResult/blob/main/README.md) | 简体中文

OpResult 是一个轻量的 .NET Result Pattern 类库，用显式 `Ok` 和 `Err` 路径表达业务流程。它兼容 Native AOT。

它提供两个一等结果容器：

- `OpResult`：用于成功时不携带载荷、失败时携带 `OpError` 的操作。
- `OpResult<T>`：用于成功时携带 non-null 载荷、失败时携带 `OpError` 的操作。

`OpError` 暴露 `Message` 和可选的 `InnerError`。它是由 `OpResults.Err(...)` 创建的错误详情对象，并且可以转换成失败的 `OpResult` 或 `OpResult<T>`。

## 安装

```bash
dotnet add package RokyZevon.OpResult
```

这个包同时包含 runtime library 和默认 Roslyn analyzer。Analyzer 诊断是 OpResult 默认语义的一部分，也会在命令行构建中运行。

## Analyzer 诊断

OpResult 包含用于核心 result-flow 规则的 analyzer 诊断：

- `OPRESULT001`：只在证明 `IsOk` 后读取 `Value`。
- `OPRESULT002`：只在证明 `IsErr` 后读取 `Error`。
- `OPRESULT003`：使用 `IsOk` / `IsErr`，不要用 null 或空消息伪分支测试。
- `OPRESULT004`：消费返回的 `OpResult` 值。
- `OPRESULT005`：使用 `ToErr` 或 `OpResults.Err(message, innerError)` 保留 `OpError` 链。
- `OPRESULT006`：偏好扁平的同步 `Then` 链；详见 [Then 使用规范](https://github.com/RokyZevon/OpResult/blob/main/docs/then-chaining.zh.md)。
- `OPRESULT007` 禁止用 `OpError` 或 `OpError?` 作 `OpResult<T>` 的成功值类型，也涵盖 `OpResults.Ok(error)` 推断出该类型的情况。若 `error` 的类型为 `OpError`，`OpResults.Ok((object)error)` 和 `OpResults.Ok<object>(error)` 也会报错。返回 `OpResult<object>` 的方法可以直接写 `return error;` 来传递失败。

`OPRESULT001`–`OPRESULT006` 默认为警告。`OPRESULT007` 默认为错误，普通构建遇到它就会失败。

如果项目把 warning 当成 error，升级前请先看 [Then 使用规范](https://github.com/RokyZevon/OpResult/blob/main/docs/then-chaining.zh.md)，其中说明了如何配置或局部抑制 `OPRESULT006`。

错误示例：

```csharp
OpResult<User> result = FindUser(userId);
return result.Value.DisplayName; // OPRESULT001
```

正确示例：

```csharp
OpResult<User> result = FindUser(userId);

if (result.IsErr)
{
    return $"Could not load user: {result.Error.Message}";
}

return result.Value.DisplayName;
```

使用 `.editorconfig` 配置诊断级别：

```ini
[*.cs]
dotnet_diagnostic.OPRESULT001.severity = error
dotnet_diagnostic.OPRESULT004.severity = none
```

## 快速开始

让可能失败的操作返回 `OpResult<T>`。传统 .NET 短路风格可以先用 `IsErr` 或 `IsOk` 做 guard，再在已确认的分支上直接读取 `Error` 或 `Value`。

```csharp
public string GetUserDisplayName(Guid userId)
{
    OpResult<User> result = FindUser(userId);

    if (result.IsErr)
    {
        return $"Could not load user: {result.Error.Message}";
    }

    User user = result.Value;
    return $"Loaded {user.DisplayName}.";
}
```

多步骤工作流可以用 `ThenAsync` 串联异步且会产生 result 的步骤；如果最终分支映射是同步逻辑，先 `await` pipeline，再使用 `Match`。

```csharp
public async Task<string> GetUserDisplayNameAsync(Guid userId)
{
    OpResult<User> result = await ValidateUserIdAsync(userId)
        .ThenAsync(() => LoadUserAsync(userId))
        .ThenAsync(user => EnsureActiveAsync(user));

    return result.Match(
        onOk: user => $"Loaded {user.DisplayName}.",
        onErr: error => $"Could not load user: {error.Message}");
}

Task<OpResult> ValidateUserIdAsync(Guid userId) =>
    validationService.ValidateUserIdAsync(userId);

Task<OpResult<User>> LoadUserAsync(Guid userId) =>
    repository.LoadUserAsync(userId);

Task<OpResult<User>> EnsureActiveAsync(User user) =>
    userPolicy.EnsureActiveAsync(user);
```

## 用法

### 如何选择 API

| 使用 | 适合场景 |
| --- | --- |
| `IsOk` / `IsErr` + `Value` / `Error` | 使用传统 .NET 分支、early return、短路流程，或局部直接读取成功值或错误详情。 |
| `Then` / `ThenAsync` | 继续执行另一个可能失败的操作。遇到 `Err` 会短路，不调用后续 continuation。 |
| `Match` | 当两个分支 handler 都是同步逻辑时，结束工作流。 |
| `MatchAsync` | 当任一分支 handler 调用异步工作并返回 `Task` 时，结束工作流。 |
| `OnOk` / `OnErr` | 执行日志、指标、审计等副作用，不改变 result。 |
| `TryInvoke` / `TryInvokeAsync` | 把会抛异常的边界代码适配成 `OpResult` / `OpResult<T>`。 |

### 创建结果

命令型操作不产生成功值，使用 `OpResult`：

```csharp
OpResult SaveAuditLog(string text)
{
    if (string.IsNullOrWhiteSpace(text))
    {
        return OpResults.Err("Audit text is required.");
    }

    File.AppendAllText("audit.log", text);
    return OpResults.Ok();
}
```

查询型操作会产生 non-null 成功值，使用 `OpResult<T>`：

```csharp
OpResult<User> FindUser(Guid id)
{
    User? user = repository.Find(id);

    return user is null
        ? OpResults.Err("User was not found.")
        : OpResults.Ok(user);
}
```

non-null 的 `T` 也可以直接作为成功的 `OpResult<T>` 返回：

```csharp
OpResult<int> CountActiveUsers()
{
    return repository.CountActiveUsers();
}
```

### Guard 后读取 Value 和 Error

`Value` 和 `Error` 是用于直接分支处理的一等 API。先检查 result 分支，再读取对应属性。

```csharp
string FormatUser(Guid userId)
{
    OpResult<User> result = FindUser(userId);

    if (result.IsErr)
    {
        logger.Warn(result.Error.Message);
        return "User unavailable.";
    }

    User user = result.Value;
    return user.DisplayName;
}
```

对于没有成功载荷的 `OpResult`，只在失败分支读取 `Error`：

```csharp
void SaveAuditOrLog(string text)
{
    OpResult saved = SaveAuditLog(text);

    if (saved.IsErr)
    {
        logger.Warn(saved.Error.Message);
        return;
    }

    logger.Info("Audit log saved.");
}
```

### 使用 InnerError 包装错误

当上层操作需要保留下层失败来源时，使用 `InnerError`。在 `IsErr` guard 之后，`result.Error.ToErr(...)` 会创建一个新的外层 `OpError`，并把原错误保存在 `InnerError` 中。

```csharp
OpResult<UserProfile> LoadProfile(Guid userId)
{
    OpResult<User> userResult = LoadUser(userId);

    if (userResult.IsErr)
    {
        return userResult.Error.ToErr("获取用户资料失败");
    }

    return profileRepository.Load(userResult.Value.Id);
}
```

如果你已经持有内层错误，并且需要直接创建外层错误，可以使用 `OpResults.Err(message, innerError)`：

```csharp
if (userResult.IsErr)
{
    return OpResults.Err("获取用户资料失败", userResult.Error);
}
```

用于一行显示或日志记录时，`ToString()` 会按外层到内层输出错误链，并跳过空消息：

```csharp
OpError error = OpResults.Err("用户不存在")
    .ToErr("获取用户资料失败");

logger.LogError("{Error}", error);
```

预期显示：

```text
获取用户资料失败 -> 用户不存在
```

如果错误链里所有 message 都为空，`ToString()` 返回 `"<error>"`。`ToString()` 只用于人类可读显示，不是稳定的解析协议。

### 使用 Is 识别已知错误

`source.Is(target)` 从 `source` 自身开始，沿 `InnerError` 逐层使用 `ReferenceEquals` 比较实例。两个参数都为 `null` 时返回 `true`，只有一个为 `null` 时返回 `false`。

```csharp
var missing = OpResults.Err("商品未采集");
var error = missing.ToErr("查询认领中心失败").ToErr("获取商品资料失败");

error.Is(missing); // true
error.Is(OpResults.Err("商品未采集")); // false
```

请预先定义哨兵错误并复用同一个实例。根据消息重新创建或反序列化得到的错误会失去原始实例身份。避免用空白消息定义哨兵错误，因为没有内层错误且消息为空白时，`OpResults.Err` 会复用 `OpError.Empty`。

### 使用 Then 和 ThenAsync 串联步骤

当下一个同步步骤也可能失败时，使用 `Then`。它只会在当前结果为 `Ok` 时运行；如果当前结果是 `Err`，continuation 不会被调用，原始 `OpError` 会继续向后传递。

每一步只依赖前一步的成功值时，调用方 **SHOULD** 使用 `.Then(...).Then(...)`。传给同步 `Then` 的匿名成功回调 **SHOULD NOT** 直接返回另一条同步 `Then` 链。需要保留早先的值或局部错误处理时，调用方 **SHOULD** 提取具名业务步骤。规范用语、示例及例外见 [Then 使用规范](https://github.com/RokyZevon/OpResult/blob/main/docs/then-chaining.zh.md)。

```csharp
OpResult SuspendUser(Guid userId)
{
    return ValidateUserId(userId)
        .Then(() => WriteAuditEntry(userId))
        .Then(() => MarkUserSuspended(userId));
}

OpResult ValidateUserId(Guid userId) =>
    userId == Guid.Empty
        ? OpResults.Err("User id is required.")
        : OpResults.Ok();
```

`Then` 支持常见的 void/value 转换：

| 当前结果 | Continuation | 返回结果 |
| --- | --- | --- |
| `OpResult` | `Func<OpResult>` | `OpResult` |
| `OpResult` | `Func<OpResult<T>>` | `OpResult<T>` |
| `OpResult<T>` | `Func<T, OpResult<TNext>>` | `OpResult<TNext>` |
| `OpResult<T>` | `Func<T, OpResult>` | `OpResult` |

```csharp
OpResult<User> LoadValidUser(Guid userId)
{
    return ValidateUserId(userId)
        .Then(() => LoadUser(userId));
}

OpResult<string> LoadDisplayName(Guid userId)
{
    return LoadUser(userId)
        .Then(user => LoadProfile(user.Id))
        .Then(profile => OpResults.Ok(profile.DisplayName));
}

OpResult SendWelcomeEmail(Guid userId)
{
    return LoadUser(userId)
        .Then(user => emailSender.SendWelcome(user.Email));
}
```

当下一步返回 `Task<OpResult>` 或 `Task<OpResult<T>>` 时，使用 `ThenAsync`。它既可以接在直接 result 后面，也可以接在 `Task<OpResult*>` 后面，让异步 pipeline 保持链式写法。

```csharp
public Task<OpResult<string>> LoadDisplayNameAsync(Guid userId)
{
    return ValidateUserIdAsync(userId)
        .ThenAsync(() => LoadUserAsync(userId))
        .ThenAsync(user => LoadProfileAsync(user.Id))
        .ThenAsync(profile => LoadDisplayNameResultAsync(profile));
}
```

上面第一个 `ThenAsync` 接收的是 `Task<OpResult>`。后续调用接收的是 `Task<OpResult<T>>`，因此每个 continuation 都能拿到上一步的成功值。每个 `ThenAsync` continuation 都返回 `Task<OpResult>` 或 `Task<OpResult<T>>`，包括返回成功值的 `LoadDisplayNameResultAsync` 步骤：

```csharp
Task<OpResult> ValidateUserIdAsync(Guid userId) =>
    validationService.ValidateUserIdAsync(userId);

Task<OpResult<string>> LoadDisplayNameResultAsync(UserProfile profile) =>
    profileStore.LoadDisplayNameResultAsync(profile);
```

### 使用 Match 和 MatchAsync 消费结果

当工作流已经结束、两个分支都必须处理时，使用 `Match`。和 `Then` 不同，`Match` 不继续业务 pipeline，而是把 result 转成最终值，或通过 action 消费两个分支。

把有成功值的 result 折叠成另一个值：

```csharp
string response = FindUser(userId).Match(
    onOk: user => $"Loaded {user.DisplayName}.",
    onErr: error => $"Could not load user: {error.Message}");
```

把没有成功载荷的 result 折叠成另一个值：

```csharp
string status = SaveAuditLog(text).Match(
    onOk: () => "Audit log saved.",
    onErr: error => $"Audit log failed: {error.Message}");
```

通过 action 消费两个分支：

```csharp
FindUser(userId).Match(
    onOk: user => logger.Info($"Loaded {user.Id}."),
    onErr: error => logger.Warn(error.Message));
```

如果 result 来自异步 pipeline，但两个分支 handler 都是同步逻辑，先 `await` pipeline 得到 result，再调用 `Match`：

```csharp
OpResult<User> result = await ValidateUserIdAsync(userId)
    .ThenAsync(() => LoadUserAsync(userId))
    .ThenAsync(user => EnsureActiveAsync(user));

string message = result.Match(
    onOk: user => $"Loaded {user.DisplayName}.",
    onErr: error => $"Could not load user: {error.Message}");
```

当分支 handler 是异步的，并返回 `Task<TResult>` 或 `Task` 时，使用 `MatchAsync`。

```csharp
string message = await ValidateUserIdAsync(userId)
    .ThenAsync(() => LoadUserAsync(userId))
    .ThenAsync(user => EnsureActiveAsync(user))
    .MatchAsync(
        onOk: user => FormatLoadedUserAsync(user),
        onErr: error => FormatLoadErrorAsync(error));
```

```csharp
Task<string> FormatLoadedUserAsync(User user) =>
    localization.FormatAsync("user.loaded", user.DisplayName);

Task<string> FormatLoadErrorAsync(OpError error) =>
    localization.FormatAsync("user.failed", error.Message);
```

`MatchAsync` 也可以通过异步 action 消费两个分支：

```csharp
await LoadUserAsync(userId).MatchAsync(
    onOk: user => WriteLoadedAuditAsync(user),
    onErr: error => WriteFailedAuditAsync(error));
```

```csharp
Task WriteLoadedAuditAsync(User user) =>
    audit.WriteAsync($"Loaded {user.Id}.");

Task WriteFailedAuditAsync(OpError error) =>
    audit.WriteAsync($"Failed: {error.Message}");
```

### 使用 OnOk 和 OnErr 执行副作用

日志、指标、审计等不应改变原结果的副作用，可以使用 `OnOk` 和 `OnErr`：

```csharp
OpResult<User> loaded = LoadUser(userId)
    .OnOk(user => metrics.Increment("user.loaded"))
    .OnErr(error => logger.Warn(error.Message));
```

异步副作用使用 `OnOkAsync` 和 `OnErrAsync`。它们也可以直接接在 `Task<OpResult>` 和 `Task<OpResult<T>>` 后面，让异步流程保持链式写法：

```csharp
OpResult<User> loaded = await LoadUserAsync(userId)
    .OnOkAsync(user => audit.WriteAsync($"Loaded {user.Id}."))
    .OnErrAsync(error => audit.WriteAsync($"Load failed: {error.Message}"));
```

### 使用 TryInvoke 包装异常边界

在需要把异常边界折叠成 `Err` 结果的位置，使用 `TryInvoke` 和 `TryInvokeAsync`：

```csharp
OpResult written = OpResults.TryInvoke(
    () => File.WriteAllText(path, text));

OpResult<User> loaded = OpResults.TryInvoke(
    () => legacyRepository.LoadUser(userId));

OpResult saved = await OpResults.TryInvokeAsync(
    () => repository.SaveAsync(user, cancellationToken));

OpResult<User> fetched = await OpResults.TryInvokeAsync(
    () => repository.LoadUserAsync(userId, cancellationToken));
```

`TryInvoke` 使用零参数委托。需要传入参数或 cancellation token 时，通过 lambda 或闭包传给实际业务方法。

边界规则如下：

- null delegate 会抛出 `ArgumentNullException`。
- 非取消异常会转成 `Err`，错误消息以完整异常类型名开头。
- inner exception 会保留为 `OpError.InnerError` 链。
- 返回 null task 或 null payload 会转成 `Err("Operation returned null.")`。
- `OperationCanceledException` 及其派生的取消异常会继续传播。

例如，`InvalidOperationException("outer failed", new ArgumentException("bad user id"))` 会显示为：

```text
System.InvalidOperationException: outer failed -> System.ArgumentException: bad user id
```

## 结果边界

成功载荷按 non-null 设计。`OpResult<User?>` 和 `OpResults.Ok<User?>(null)` 不属于受支持的成功模型。

`default(OpResult)` 和 `default(OpResult<T>)` 都是空错误消息的 `Err` 结果。

null、空字符串和空白错误消息都会归一化为 `string.Empty`：

```csharp
OpResult result = OpResults.Err("   ");

Console.WriteLine(result.IsErr);          // True
Console.WriteLine(result.Error!.Message); // ""
```

错分支属性读取是运行时兜底，不是控制流 API：

- 在 `Err` 结果上读取 `Value` 会返回 `default(T)`。
- 在 `Ok` 结果上读取 `Error` 会返回空消息 `OpError`。

不要用 `Value != null`、`Error != null` 或 `Error.Message == string.Empty` 判断结果是 `Ok` 还是 `Err`。请使用 `IsOk`、`IsErr`、`Then` 或 `Match`。
