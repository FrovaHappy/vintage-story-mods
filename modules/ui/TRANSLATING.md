# Translating SystemUI messages

Update `en`, `es-es`, `es-419` and `ru`. Use these tags only in SystemUI rich
text. Buttons, search results and VTML tooltips use separate renderers.

```json
{
  "gui-trade-wanted-bonus": "Wanted <<positive>>(+{0}% more)<</positive>>",
  "example": "<<gold>><<bold>>{1}<</bold>> <<icon:gear>><</gold>>\n{0}"
}
```

Move `{0}`, `{1}` and icons to suit the sentence. Keep their counts and numbers.
Use `{{` and `}}` for literal braces and `\n` for a line break in JSON.
Keep each placeholder inside one text segment. Values appear literally even
when a player's name contains a tag.

Close styles in reverse order. `bold`, `positive`, `negative`, `warning`,
`muted` and `gold` use the current theme. `<<color:#AABBCC>>…<</color>>`
sets RGB and `<<size:18>>…<</size>>` sets font size (1–96). Each closing
tag restores the previous style. Invalid or unpaired tags remain visible.

Keep existing icon names such as `gear`, `check`, `right`, `return`, `up`
and `down`. Resource tags include `<<svg:domain:path>>`,
`<<item:game:gear-rusty>>` and `<<block:game:rock-granite>>`.

Developers: pass the full `domain:key` and arguments to `Localized`,
use `Message` for an unformatted template and `Literal` for external text.
Run `dotnet test tests/SystemUI.Tests` after translation changes.
