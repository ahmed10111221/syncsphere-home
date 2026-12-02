USE SmartHomeDB;
GO

-- Insert sample user
INSERT INTO Users (FullName, Email, PasswordHash)
VALUES
('Student User', 'student@example.com', 'DEMO_NOT_VALID_HASH');

-- Get User ID
DECLARE @UserID INT;

SELECT @UserID = UserID
FROM Users
WHERE Email = 'student@example.com';

-- Insert rooms
INSERT INTO Rooms (UserID, RoomName, RoomType)
VALUES
(@UserID, 'Living Room', 'Living Room'),
(@UserID, 'Bedroom', 'Bedroom'),
(@UserID, 'Kitchen', 'Kitchen'),
(@UserID, 'Bathroom', 'Bathroom');

-- Insert devices
INSERT INTO Devices (RoomID, DeviceName, DeviceType, IsOn)
SELECT RoomID, 'Smart Light', 'Lighting', 1
FROM Rooms WHERE UserID = @UserID
AND RoomName = 'Living Room';

INSERT INTO Devices (RoomID, DeviceName, DeviceType, IsOn)
SELECT RoomID, 'Smart TV', 'Entertainment', 0
FROM Rooms WHERE UserID = @UserID
AND RoomName = 'Living Room';

INSERT INTO Devices (RoomID, DeviceName, DeviceType, IsOn)
SELECT RoomID, 'Smart AC', 'Temperature', 1
FROM Rooms WHERE UserID = @UserID
AND RoomName = 'Bedroom';

INSERT INTO Devices (RoomID, DeviceName, DeviceType, IsOn)
SELECT RoomID, 'Smart Camera', 'Security', 1
FROM Rooms WHERE UserID = @UserID
AND RoomName = 'Kitchen';

INSERT INTO Devices (RoomID, DeviceName, DeviceType, IsOn)
SELECT RoomID, 'Smart Light', 'Lighting', 0
FROM Rooms WHERE UserID = @UserID
AND RoomName = 'Bathroom';

-- Display data
SELECT * FROM Users;
SELECT * FROM Rooms;
SELECT * FROM Devices;