-- HelpDesk starting data. Run after helpdesk_schema.sql. Safe to run again: a row is added only when it is missing.

-- Roles
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Code = N'ADMIN')
    INSERT INTO dbo.Roles (Id, Name, Code, IsActive, IsDeleted, CreatedOn) VALUES (NEWID(), N'Admin', N'ADMIN', 1, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Code = N'SUPPORT_ENGINEER')
    INSERT INTO dbo.Roles (Id, Name, Code, IsActive, IsDeleted, CreatedOn) VALUES (NEWID(), N'Support Engineer', N'SUPPORT_ENGINEER', 1, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Code = N'EMPLOYEE')
    INSERT INTO dbo.Roles (Id, Name, Code, IsActive, IsDeleted, CreatedOn) VALUES (NEWID(), N'Employee', N'EMPLOYEE', 1, 0, SYSUTCDATETIME());

-- Ticket statuses
IF NOT EXISTS (SELECT 1 FROM dbo.TicketStatuses WHERE Code = N'OPEN')
    INSERT INTO dbo.TicketStatuses (Id, Name, Code, Color, Sequence, IsClosed, IsDeleted, CreatedOn) VALUES (NEWID(), N'Open', N'OPEN', N'#ff9800', 1, 0, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketStatuses WHERE Code = N'ASSIGNED')
    INSERT INTO dbo.TicketStatuses (Id, Name, Code, Color, Sequence, IsClosed, IsDeleted, CreatedOn) VALUES (NEWID(), N'Assigned', N'ASSIGNED', N'#9c27b0', 2, 0, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketStatuses WHERE Code = N'IN_PROGRESS')
    INSERT INTO dbo.TicketStatuses (Id, Name, Code, Color, Sequence, IsClosed, IsDeleted, CreatedOn) VALUES (NEWID(), N'In Progress', N'IN_PROGRESS', N'#2196f3', 3, 0, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketStatuses WHERE Code = N'RESOLVED')
    INSERT INTO dbo.TicketStatuses (Id, Name, Code, Color, Sequence, IsClosed, IsDeleted, CreatedOn) VALUES (NEWID(), N'Resolved', N'RESOLVED', N'#4caf50', 4, 1, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketStatuses WHERE Code = N'CLOSED')
    INSERT INTO dbo.TicketStatuses (Id, Name, Code, Color, Sequence, IsClosed, IsDeleted, CreatedOn) VALUES (NEWID(), N'Closed', N'CLOSED', N'#607d8b', 5, 1, 0, SYSUTCDATETIME());

-- Ticket priorities
IF NOT EXISTS (SELECT 1 FROM dbo.TicketPriorities WHERE Code = N'LOW')
    INSERT INTO dbo.TicketPriorities (Id, Name, Code, Color, SlaHours, SortOrder, IsDeleted, CreatedOn) VALUES (NEWID(), N'Low', N'LOW', N'#3b6d11', 48, 1, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketPriorities WHERE Code = N'MEDIUM')
    INSERT INTO dbo.TicketPriorities (Id, Name, Code, Color, SlaHours, SortOrder, IsDeleted, CreatedOn) VALUES (NEWID(), N'Medium', N'MEDIUM', N'#185fa5', 24, 2, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketPriorities WHERE Code = N'HIGH')
    INSERT INTO dbo.TicketPriorities (Id, Name, Code, Color, SlaHours, SortOrder, IsDeleted, CreatedOn) VALUES (NEWID(), N'High', N'HIGH', N'#ba7517', 8, 3, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketPriorities WHERE Code = N'CRITICAL')
    INSERT INTO dbo.TicketPriorities (Id, Name, Code, Color, SlaHours, SortOrder, IsDeleted, CreatedOn) VALUES (NEWID(), N'Critical', N'CRITICAL', N'#d94141', 4, 4, 0, SYSUTCDATETIME());

-- Departments
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE Name = N'IT Support')
    INSERT INTO dbo.Departments (Id, Name, Description, IsActive, IsDeleted, CreatedOn) VALUES (NEWID(), N'IT Support', N'Handles technical issues', 1, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE Name = N'Human Resources')
    INSERT INTO dbo.Departments (Id, Name, Description, IsActive, IsDeleted, CreatedOn) VALUES (NEWID(), N'Human Resources', N'Handles HR operations', 1, 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE Name = N'Finance')
    INSERT INTO dbo.Departments (Id, Name, Description, IsActive, IsDeleted, CreatedOn) VALUES (NEWID(), N'Finance', N'Handles finance operations', 1, 0, SYSUTCDATETIME());

-- Ticket categories
IF NOT EXISTS (SELECT 1 FROM dbo.TicketCategories WHERE Name = N'Software')
    INSERT INTO dbo.TicketCategories (Id, Name, Description, IsDeleted, CreatedOn) VALUES (NEWID(), N'Software', N'Software related issues', 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketCategories WHERE Name = N'Hardware')
    INSERT INTO dbo.TicketCategories (Id, Name, Description, IsDeleted, CreatedOn) VALUES (NEWID(), N'Hardware', N'Hardware related issues', 0, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.TicketCategories WHERE Name = N'Network')
    INSERT INTO dbo.TicketCategories (Id, Name, Description, IsDeleted, CreatedOn) VALUES (NEWID(), N'Network', N'Network related issues', 0, SYSUTCDATETIME());

-- Admin user: added only while the database has no users. Change the password after the first sign-in.
IF NOT EXISTS (SELECT 1 FROM dbo.Users)
    INSERT INTO dbo.Users (Id, FirstName, LastName, Email, PasswordHash, RoleId, DepartmentId, IsActive, IsDeleted, CreatedOn)
    SELECT NEWID(), N'System', N'Administrator', N'admin@helpdesk.com', N'$2a$11$pj75KVR1TbaqArql6YVVn.JbIslH7GsMUGV7fBvpI23B8YbrY4wx2',
           (SELECT Id FROM dbo.Roles WHERE Code = N'ADMIN' AND IsDeleted = 0),
           (SELECT TOP (1) Id FROM dbo.Departments WHERE IsDeleted = 0 ORDER BY Name),
           1, 0, SYSUTCDATETIME();
