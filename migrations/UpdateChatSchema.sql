-- Drop existing tables and relations
DROP TABLE IF EXISTS "ChatUser" CASCADE;

-- Modify Chat table
ALTER TABLE "Chat"
DROP COLUMN IF EXISTS "State";

-- Add new columns to Chat table
ALTER TABLE "Chat"
ADD COLUMN IF NOT EXISTS "State" varchar(50) NOT NULL DEFAULT 'Pending',
ADD COLUMN IF NOT EXISTS "CreatorId" integer NOT NULL,
ADD COLUMN IF NOT EXISTS "ParticipantId" integer NOT NULL;

-- Add foreign key constraints
ALTER TABLE "Chat"
ADD CONSTRAINT "FK_Chat_Users_CreatorId" FOREIGN KEY ("CreatorId") REFERENCES "Users" ("Id") ON DELETE CASCADE,
ADD CONSTRAINT "FK_Chat_Users_ParticipantId" FOREIGN KEY ("ParticipantId") REFERENCES "Users" ("Id") ON DELETE CASCADE;