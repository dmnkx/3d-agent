namespace Alice.Platform
{
    /// <summary>상주 창의 메뉴에서 고른 동작. 값은 메뉴 항목 번호로 쓰므로 0을 쓰지 않는다.</summary>
    public enum DesktopCommand
    {
        Conversation = 1,
        ToggleTopmost = 2,
        ClickThrough = 3,
        Quit = 4,
    }
}
