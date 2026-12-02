USE SmartHomeDB;
GO

ALTER TABLE dbo.Users
ADD
    PhoneNumber NVARCHAR(20) NULL,

    AccountType NVARCHAR(50) NOT NULL
        CONSTRAINT DF_Users_AccountType
        DEFAULT ('Home Owner'),

    TermsAcceptedAt DATETIME2 NULL;
GO

SELECT * FROM dbo.Users;