-- First, back up existing chat relationships
CREATE TEMP TABLE chat_relationships AS
SELECT DISTINCT c.id as chat_id, 
       array_agg(cu.userid) as user_ids,
       c.name,
       c.algorithm,
       c.padding,
       c.modecipher,
       c.createdat
FROM "Chat" c
JOIN "ChatUser" cu ON c.id = cu.chatid
GROUP BY c.id, c.name, c.algorithm, c.padding, c.modecipher, c.createdat;

-- Drop existing ChatUser table and its constraints
DROP TABLE IF EXISTS "ChatUser";

-- Modify Chat table
ALTER TABLE "Chat" DROP CONSTRAINT IF EXISTS "FK_Chat_Users_CreatorId";
ALTER TABLE "Chat" DROP CONSTRAINT IF EXISTS "FK_Chat_Users_ParticipantId";

-- Add new columns to Chat
ALTER TABLE "Chat"
    ADD COLUMN IF NOT EXISTS "State" varchar(50) NOT NULL DEFAULT 'Pending',
    ADD COLUMN IF NOT EXISTS "CreatorId" integer,
    ADD COLUMN IF NOT EXISTS "ParticipantId" integer;

-- Migrate existing data
UPDATE "Chat" c
SET 
    "CreatorId" = (SELECT user_ids[1] FROM chat_relationships WHERE chat_id = c.id),
    "ParticipantId" = (SELECT user_ids[2] FROM chat_relationships WHERE chat_id = c.id)
WHERE EXISTS (SELECT 1 FROM chat_relationships WHERE chat_id = c.id);

-- Make columns NOT NULL after migration
ALTER TABLE "Chat" 
    ALTER COLUMN "CreatorId" SET NOT NULL,
    ALTER COLUMN "ParticipantId" SET NOT NULL;

-- Add foreign key constraints
ALTER TABLE "Chat"
    ADD CONSTRAINT "FK_Chat_Users_CreatorId" 
        FOREIGN KEY ("CreatorId") REFERENCES "Users" ("Id") ON DELETE CASCADE,
    ADD CONSTRAINT "FK_Chat_Users_ParticipantId" 
        FOREIGN KEY ("ParticipantId") REFERENCES "Users" ("Id") ON DELETE CASCADE;

-- Create indexes for better performance
CREATE INDEX IF NOT EXISTS "IX_Chat_CreatorId" ON "Chat" ("CreatorId");
CREATE INDEX IF NOT EXISTS "IX_Chat_ParticipantId" ON "Chat" ("ParticipantId");

-- Clean up
DROP TABLE chat_relationships;