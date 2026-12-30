namespace EugeneCha.PelicanPhone.Framework;

/// <summary>다른 모드가 <see cref="IPelicanPhoneApi"/>로 휴대폰에 더한 것.</summary>
internal sealed class Extensions
{
    public List<PhoneApp> Apps { get; } = new();
    public List<Action<IPhoneScreen>> Tasks { get; } = new();
    public List<Action<IPhoneScreen, string>> ChatRows { get; } = new();
    public List<PhotoAction> PhotoActions { get; } = new();
    public List<Func<string?>> Reminders { get; } = new();
    public List<Func<IEnumerable<string>>> KeptPhotos { get; } = new();
}

/// <summary>다른 모드가 더한 앱의 이름, 아이콘에 붙는 수, 첫 화면.</summary>
internal sealed record AppExtension(Func<string> GetName, Func<int> GetBadge, Action<IPhoneScreen> Build);

/// <summary>카메라로 찍은 사진 화면의 버튼.</summary>
internal sealed record PhotoAction(Func<string> GetText, Func<string, bool> IsAvailable, Action<IPhoneScreen, string, string> OnClick);
