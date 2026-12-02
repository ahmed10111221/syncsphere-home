USE SmartHomeDB;
GO

-- 1. Display all tables

SELECT
    TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
AND TABLE_SCHEMA = 'dbo'
ORDER BY TABLE_NAME;


-- 2. Display total number of tables

SELECT COUNT(*) AS TotalTables
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
AND TABLE_SCHEMA = 'dbo';


-- 3. Display all Foreign Keys

SELECT
    FK.name AS ForeignKeyName,
    OBJECT_NAME(FK.parent_object_id) AS ChildTable,
    OBJECT_NAME(FK.referenced_object_id) AS ParentTable,
    FK.is_disabled AS IsDisabled,
    FK.is_not_trusted AS IsNotTrusted
FROM sys.foreign_keys FK
ORDER BY ChildTable;


-- 4. Display number of records in each table

SELECT
    T.name AS TableName,
    SUM(P.rows) AS TotalRecords
FROM sys.tables T
JOIN sys.partitions P
    ON T.object_id = P.object_id
WHERE P.index_id IN (0, 1)
AND SCHEMA_NAME(T.schema_id) = 'dbo'
GROUP BY T.name
ORDER BY T.name;


-- 5. Check database constraints

DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS;