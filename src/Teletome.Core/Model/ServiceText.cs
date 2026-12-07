namespace Teletome.Core.Model;

/* Служебные сообщения словами — как их пишет сам Telegram по-русски. Незнакомое действие показываем его названием из
   экспорта: в новых версиях Telegram Desktop они добавляются, а сообщение терять нельзя */
public static class ServiceText
{
    public static string Describe(ServiceMessage m)
    {
        var who = m.Actor?.Name ?? "Кто-то";
        var members = m.Members.Count > 0 ? string.Join(", ", m.Members) : null;
        return m.Action switch
        {
            "create_channel" => $"Канал «{m.Title}» создан",
            "create_group" => $"{who} создаёт группу «{m.Title}»",
            "migrate_to_supergroup" or "migrate_from_group" => "Группа преобразована в супергруппу",
            "invite_members" => members is null ? $"{who} добавляет участников" : $"{who} добавляет: {members}",
            "remove_members" => members is null ? $"{who} удаляет участника" :
                members == who ? $"{who} покидает группу" : $"{who} удаляет: {members}",
            "join_group_by_link" => $"{who} вступает в группу по ссылке",
            "join_group_by_request" => $"{who} вступает в группу по заявке",
            "pin_message" => m.PinnedMessageId is null ? $"{who} закрепляет сообщение" : $"{who} закрепляет сообщение №{m.PinnedMessageId}",
            "edit_group_title" => $"{who} меняет название на «{m.Title}»",
            "edit_group_photo" => $"{who} меняет фото группы",
            "delete_group_photo" => $"{who} удаляет фото группы",
            "phone_call" => Call(m),
            "group_call" => m.DurationSeconds is { } d ? $"Видеочат, {Duration.Format(d)}" : $"{who} начинает видеочат",
            "group_call_scheduled" => "Запланирован видеочат",
            "invite_to_group_call" => $"{who} приглашает в видеочат",
            "score_in_game" => $"{who} набирает очки в игре",
            "history_clear" => "История очищена",
            "set_messages_ttl" => "Изменено автоудаление сообщений",
            "edit_chat_theme" => $"{who} меняет тему чата",
            "topic_created" => $"Создана тема «{m.Title}»",
            "topic_edit" => $"Тема изменена: «{m.Title}»",
            "boost_apply" => $"{who} усиливает канал",
            "paid_messages_price_change" => "Изменена цена сообщений",
            "suggest_profile_photo" => $"{who} предлагает фото профиля",
            "requested_peer" => $"{who} отправляет контакт",
            "gift_premium" or "gift_code" or "gift_stars" or "send_star_gift" => $"{who} дарит подарок",
            "giveaway_launch" => "Запущен розыгрыш",
            "giveaway_results" => "Итоги розыгрыша",
            "screenshot_taken" => $"{who} делает снимок экрана",
            "bot_allowed" or "web_app_bot_allowed" => "Разрешены сообщения от бота",
            _ => m.Action.Replace('_', ' '),
        };
    }

    static string Call(ServiceMessage m)
    {
        var missed = m.DiscardReason is "missed" or "busy";
        if (missed) return m.DiscardReason == "busy" ? "Звонок отклонён" : "Пропущенный звонок";
        return m.DurationSeconds is { } d ? $"Звонок, {Duration.Format(d)}" : "Звонок";
    }
}
