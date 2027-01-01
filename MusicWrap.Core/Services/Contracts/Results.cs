namespace MusicWrap.Core.Services.Contracts;

public readonly union Result<T>(T, Exception);

public record class None(Exception? Error = null);
public record class Some<T>(T Value);

public readonly union Option<T>(None, Some<T>);