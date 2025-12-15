namespace AgentPlatform.Core.Repositories;

using Microsoft.Azure.Cosmos;
using AgentPlatform.Core.Interfaces;
using AgentPlatform.Shared.Models;

public class UserRepository : IUserRepository
{
    private readonly Container _container;

    public UserRepository(CosmosClient cosmosClient, string databaseName)
    {
        _container = cosmosClient.GetContainer(databaseName, "users");
    }

    public async Task<UserProfile?> GetByIdAsync(string userId)
    {
        try
        {
            var response = await _container.ReadItemAsync<UserProfile>(userId, new PartitionKey(userId));
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<UserProfile?> GetByEmailAsync(string email)
    {
        var query = new QueryDefinition("SELECT * FROM c WHERE c.email = @email")
            .WithParameter("@email", email);
        
        var iterator = _container.GetItemQueryIterator<UserProfile>(query);
        
        if (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync();
            return response.FirstOrDefault();
        }
        
        return null;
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

    public async Task DeleteAsync(string userId)
    {
        await _container.DeleteItemAsync<UserProfile>(userId, new PartitionKey(userId));
    }
}
