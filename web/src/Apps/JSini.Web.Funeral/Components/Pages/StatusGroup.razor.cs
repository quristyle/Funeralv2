namespace JSini.Web.Funeral.Components.Pages;

public partial class StatusGroup
{
    private static readonly (string Href, string Title, string Hint)[] Links =
    [
        ("/funeral/status/funeral-info", "빈소 정보", "빈소별 고인·상주·시설 사용 정보"),
        ("/funeral/status/funeral-status", "빈소 현황", "호실별 사용 현황과 장비 상태"),
        ("/funeral/status/deceased-status", "고인 현황", "고인 목록과 진행 상태"),
    ];
}
