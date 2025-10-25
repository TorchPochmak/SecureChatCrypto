-- Create the migrations history table for EF Core
CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" varchar(150) NOT NULL,
    "ProductVersion" varchar(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

-- Create Users table with PostgreSQL types
CREATE TABLE IF NOT EXISTS "Users" (
    "Id" SERIAL PRIMARY KEY,
    "Email" varchar(100) NOT NULL UNIQUE,
    "PasswordHash" text NOT NULL,
    "Username" varchar(50) NOT NULL,
    "CreatedAt" timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    "LastLogin" timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);

-- Create Chat table
CREATE TABLE IF NOT EXISTS "Chat" (
    "Id" SERIAL PRIMARY KEY,
    "Name" varchar(100),
    "Algorithm" varchar(50) NOT NULL,
    "Padding" varchar(50),
    "ModeCipher" varchar(50),
    "CreatedAt" timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);

-- Create ChatUser junction table
CREATE TABLE IF NOT EXISTS "ChatUser" (
    "UserId" integer NOT NULL,
    "ChatId" integer NOT NULL,
    "JoinedAt" timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT "PK_ChatUser" PRIMARY KEY ("UserId", "ChatId"),
    CONSTRAINT "FK_ChatUser_Users" FOREIGN KEY ("UserId")
        REFERENCES "Users" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ChatUser_Chat" FOREIGN KEY ("ChatId")
        REFERENCES "Chat" ("Id") ON DELETE CASCADE
);

-- Create indexes for better performance
CREATE INDEX IF NOT EXISTS "IX_Users_Email" ON "Users" ("Email");
CREATE INDEX IF NOT EXISTS "IX_ChatUser_ChatId" ON "ChatUser" ("ChatId");

-- Grant permissions (adjust if needed)
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA public TO current_user;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO current_user;