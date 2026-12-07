namespace Teletome.Core;

/* Служебные слова русского и английского для «частых слов». Хранятся в нормализованном виде: строчные, «ё» → «е» */
internal static class StopWords
{
    static readonly HashSet<string> Set = new(StringComparer.Ordinal);

    static StopWords()
    {
        foreach (var w in (Russian + " " + English).Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)) Set.Add(Normalize(w));
    }

    public static bool Contains(string normalizedWord) => Set.Contains(normalizedWord);

    public static string Normalize(string word) => word.ToLowerInvariant().Replace('ё', 'е');

    const string Russian = """
        и в во не что он на я с со как а то все она так его но да ты к у же вы за бы по только ее мне было вот от меня еще нет о из ему
        теперь когда даже ну вдруг ли если уже или ни быть был него до вас нибудь опять уж вам ведь там потом себя ничего ей может они
        тут где есть надо ней для мы тебя их чем была сам чтоб без будто чего раз тоже себе под будет ж тогда кто этот того потому
        этого какой совсем ним здесь этом один почти мой тем чтобы нее сейчас были куда зачем всех никогда можно при наконец два об
        другой хоть после над больше тот через эти нас про всего них какая много разве три эту моя впрочем хорошо свою этой перед
        иногда лучше чуть том нельзя такой им более всегда конечно всю между это очень просто нужно буду будут которой который
        которые которая которое также свой свои своё твой твоя наш наша ваш ваша тебе нам вами нами ими ним ней них пока например
        вообще либо чтото кое кто-то что-то какой-то как-то ладно давай давайте спасибо пожалуйста привет здравствуйте ок окей
        ага угу ахах хах хаха лол снова всё ещё тоже именно тогда сразу такие такая такое такого таких этому этим этих эта это
        себя собой собою чем кем чей чья чьё мною тобой нею ею нём ней можем могу может можете могут должен должна должны
        надо нужна нужен нужны было была были будешь будем будете стало стал стала стали стать есть нету нету также либо
        вроде типа короче значит видимо наверное кстати вообще снова опять ещё уже тут там сюда туда оттуда отсюда
        """;

    const string English = """
        the and for are but not you all any can had her was one our out day get has him his how man new now old see two way who boy
        did its let put say she too use that with have this will your from they know want been good much some time very when come
        here just like long make many over such take than them well were what which would there their about could other into only
        then these those also back after should because while where being before between both each does doing done off once same
        why how our ours yours his hers theirs myself yourself itself themselves dont cant wont isnt arent wasnt didnt doesnt
        its i'm i've that's it's don't can't won't isn't aren't wasn't didn't doesn't http https www com org net
        """;
}
