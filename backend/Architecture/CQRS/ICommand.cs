namespace HomeSync.Api.Architecture.CQRS;

public interface ICommand { }
public interface ICommand<out TResult> { }
