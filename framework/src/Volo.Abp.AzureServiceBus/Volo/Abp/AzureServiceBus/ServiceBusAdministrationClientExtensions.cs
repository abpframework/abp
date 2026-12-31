using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;

namespace Volo.Abp.AzureServiceBus;

public static class ServiceBusAdministrationClientExtensions
{
    public static async Task SetupTopicAsync(this ServiceBusAdministrationClient client, string topicName)
    {
        if (!await client.TopicExistsAsync(topicName))
        {
            try
            {
                await client.CreateTopicAsync(topicName);
            }
            catch (ServiceBusException e) when (e.Reason == ServiceBusFailureReason.MessagingEntityAlreadyExists)
            {
                // Another consumer or publisher may have created it after the existence check.
                // Anything else with the same name (such as a queue) is still an error.
                if (!await client.TopicExistsAsync(topicName))
                {
                    throw;
                }
            }
        }
    }

    public static async Task SetupSubscriptionAsync(this ServiceBusAdministrationClient client, string topicName, string subscriptionName)
    {
        await client.SetupTopicAsync(topicName);
        if (!await client.SubscriptionExistsAsync(topicName, subscriptionName))
        {
            try
            {
                await client.CreateSubscriptionAsync(topicName, subscriptionName);
            }
            catch (ServiceBusException e) when (e.Reason == ServiceBusFailureReason.MessagingEntityAlreadyExists)
            {
                // Another consumer may have created it after the existence check.
                if (!await client.SubscriptionExistsAsync(topicName, subscriptionName))
                {
                    throw;
                }
            }
        }
    }
}
