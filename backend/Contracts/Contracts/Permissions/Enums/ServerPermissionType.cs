namespace HootOut.Contracts.Permissions.Enums
{
    public enum ServerPermissionType : short
    {
        Undefined = 0,
        SendMessages = 10,
        //DeleteMessages = 20,
        AddMembers = 30,
        //KickMembers = 40,
        CreateChannels = 50,
        UpdateChannels = 60,
        DeleteChannels = 70,
        CreateRoles = 80,
        ModifyRoles = 90,
        AssignRoles = 100,
        DeleteRoles = 110,
        //ManageEmojis = 120,
        //ManageStickers = 130
    }
}
