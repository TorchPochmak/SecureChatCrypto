TOPIC_NAME="chat-messages"

# Start Docker Compose
# Wait for Kafka to start
echo "Waiting for Kafka to start..."
sleep 20

# Create a topic
echo "Creating Kafka topic: $TOPIC_NAME"
docker exec kafka kafka-topics --create --topic "$TOPIC_NAME" --bootstrap-server localhost:9092 --partitions 1 --replication-factor 1

# List all topics to verify
echo "Listing available Kafka topics:"
docker exec kafka kafka-topics --list --bootstrap-server localhost:9092

# Produce test messages to the topic
echo "Producing messages to $TOPIC_NAME"
echo "test message 1" | docker exec -i kafka kafka-console-producer --topic "$TOPIC_NAME" --bootstrap-server localhost:9092

# Consume test messages from the topic
echo "Consuming messages from $TOPIC_NAME"
docker exec kafka kafka-console-consumer --topic "$TOPIC_NAME" --bootstrap-server localhost:9092 --from-beginning --timeout-ms 8080