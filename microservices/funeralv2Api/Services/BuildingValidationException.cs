namespace funeralv2Api.Services;

/// <summary>건물을 저장할 수 없는 까닭. 사람이 고칠 수 있는 입력 문제라 500 이 아니라 400·409 로 돌려준다.</summary>
public sealed class BuildingValidationException(string message, string code = BuildingValidationException.Invalid)
    : Exception(message)
{
    public const string Invalid = "ERR_VALIDATION";
    public const string Duplicate = "ERR_DUPLICATE";

    public string Code { get; } = code;
}
