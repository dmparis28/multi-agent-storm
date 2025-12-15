namespace AgentPlatform.Core.Repositories;

using Microsoft.Azure.Cosmos;
using AgentPlatform.Core.Interfaces;
using AgentPlatform.Shared.Models;

public class CosmosTaskRepository : ITaskRepository
{
    private readonly Container _container;

    public CosmosTaskRepository(CosmosClient client, string databaseName)
    {
        _container = client.GetContainer(databaseName, "tasks");
    }

    public async Task<AgentTask?> GetByIdAsync(string id, string userId)
    {
        try
        {
            var response = await _container.ReadItemAsync<AgentTask>(id, new PartitionKey(userId));
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IEnumerable<AgentTask>> GetByUserIdAsync(string userId, int page = 1, int pageSize = 20)
    {
        var query = new QueryDefinition("SELECT * FROM c WHERE c.UserId = @userId ORDER BY c.CreatedAt DESC OFFSET @offset LIMIT @limit")
            .WithParameter("@userId", userId)
            .WithParameter("@offset", (page - 1) * pageSize)
            .WithParameter("@limit", pageSize);

        var results = new List<AgentTask>();
        using var iterator = _container.GetItemQueryIterator<AgentTask>(query, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync();
            results.AddRange(response);
        }

        return results;
    }

    public async Task<IEnumerable<AgentTask>> GetByProjectIdAsync(string projectId)
    {
        var query = new QueryDefinition("SELECT * FROM c WHERE c.ProjectId = @projectId ORDER BY c.CreatedAt DESC")
            .WithParameter("@projectId", projectId);

        var results = new List<AgentTask>();
        using var iterator = _container.GetItemQueryIterator<AgentTask>(query);

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync();
            results.AddRange(response);
        }

        return results;
    }

    public async Task<AgentTask> CreateAsync(AgentTask task)
    {
        var response = await _container.CreateItemAsync(task, new PartitionKey(task.UserId));
        return response.Resource;
    }

    public async Task<AgentTask> UpdateAsync(AgentTask task)
    {
        var response = await _container.UpsertItemAsync(task, new PartitionKey(task.UserId));
        return response.Resource;
    }

    public async Task DeleteAsync(string id, string userId)
    {
        await _container.DeleteItemAsync<AgentTask>(id, new PartitionKey(userId));
    }

    public async Task<int> GetCountByUserIdAsync(string userId)
    {
        var query = new QueryDefinition("SELECT VALUE COUNT(1) FROM c WHERE c.UserId = @userId")
            .WithParameter("@userId", userId);

        using var iterator = _container.GetItemQueryIterator<int>(query, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });
        var response = await iterator.ReadNextAsync();
        return response.FirstOrDefault();
    }
}

public class CosmosUserRepository : IUserRepository
{
    private readonly Container _container;

    public CosmosUserRepository(CosmosClient client, string databaseName)
    {
        _container = client.GetContainer(databaseName, "users");
    }

    public async Task<UserProfile?> GetByIdAsync(string id)
    {
        try
        {
            var response = await _container.ReadItemAsync<UserProfile>(id, new PartitionKey(id));
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<UserProfile?> GetByEmailAsync(string email)
    {
        var query = new QueryDefinition("SELECT * FROM c WHERE c.Email = @email")
            .WithParameter("@email", email);

        using var iterator = _container.GetItemQueryIterator<UserProfile>(query);
        var response = await iterator.ReadNextAsync();
        return response.FirstOrDefault();
    }

    public async Task<UserProfile> CreateAsync(UserProfile user)
    {
        var response = await _container.CreateItemAsync(user, new PartitionKey(user.Id));
        return response.Resource;
    }

    public async Task<UserProfile> UpdateAsync(UserProfile user)
    {
        var response = await _container.UpsertItemAsync(user, new PartitionKey(user.Id));
        return response.Resource;
    }

    public async Task DeleteAsync(string id)
    {
        await _container.DeleteItemAsync<UserProfile>(id, new PartitionKey(id));
    }
}
