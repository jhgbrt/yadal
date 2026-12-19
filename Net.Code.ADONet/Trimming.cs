namespace Net.Code.ADONet
{
    internal static class Trimming
    {
        public const string ReflectionMessage =
            "Maps properties of the given type using reflection; they may be trimmed. "
            + "Use the source generator ([MapFromDataRecord]) or AsEnumerable(Func<IDataRecord, T>) for trimmed or AOT applications.";
        public const string DynamicCodeMessage =
            "Creates delegates for generic methods over property types at runtime. "
            + "Use the source generator ([MapFromDataRecord]) or AsEnumerable(Func<IDataRecord, T>) for AOT applications.";
    }
}
