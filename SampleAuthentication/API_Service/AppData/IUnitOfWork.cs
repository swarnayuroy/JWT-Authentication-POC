namespace API_Service.AppData
{
    public interface IUnitOfWork
    {
        public Task<bool> ExecuteAndCommit(CancellationToken cancellationToken, params Func<Task>[] operations);
    }
}
