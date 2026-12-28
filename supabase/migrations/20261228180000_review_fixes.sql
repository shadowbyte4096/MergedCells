-- Chunk 36, from the code review: an email link says what it will do before it does it; a yes or no check for a late email
-- or full records; a daily size limit and a total one on records; invisible characters can't hide a refused name; and a
-- level the developer kept isn't hidden again straight away. Checked by supabase/tests/review_fixes.sql.

-- What an opened link would do. Some inboxes open every link in an email, so opening one decides nothing: the function
-- acts only when the developer adds &yes to the address. Plain text with no link to follow, because Supabase turns an
-- Edge Function's HTML into plain text
create or replace function game.report_email_ask(code text)
returns text
language plpgsql
stable
set search_path = ''
as $$
declare
  link record;
begin
  select k.action, e.prepared_at, l.id, l.name, l.code as share_code, l.removed_at into link
  from game.report_links k
    join game.report_emails e on e.id = k.email
    join game.library_levels l on l.id = k.level
  where k.code = report_email_ask.code;
  if not found or link.prepared_at <= now() - interval '14 days' then
    return 'This link no longer works: it was used, a newer email replaced it, or it''s over 14 days old.';
  end if;
  if link.removed_at is not null then
    return 'This level is already gone.';
  end if;
  return concat_ws(E'\n\n',
    format(case link.action
      when 'keep' then 'Keep "%s" and clear its reports?'
      when 'take_down' then 'Take down "%s" for good?'
      else 'Take down "%s" for good and stop its author publishing?'
    end, game.report_name(link.name)),
    'Nothing has changed yet. To go ahead, add &yes to the end of this page''s address and open it.',
    'Level ID: ' || link.id,
    'Share code, to paste into the game''s Import and see the level:' || E'\n' || link.share_code);
end;
$$;
revoke execute on function game.report_email_ask(text) from public, anon, authenticated;

-- For .github/workflows/keep-server-awake.yml, which emails the developer when either is false. Says nothing about whom or
-- which level. The email goes daily, so 36 hours means one was missed
create or replace function public.server_health()
returns jsonb
language sql
stable
security definer
set search_path = ''
as $$
  with last_email as (
    select coalesce(max(e.prepared_at), '-infinity') as at from game.report_emails e where e.sent_at is not null)
  select jsonb_build_object(
    'emailsOnTime',
      not exists (
        select 1 from game.library_levels l, last_email m
        where l.removed_at is null and l.updated_at > m.at and l.updated_at < now() - interval '36 hours')
      and not exists (
        select 1 from game.library_reports r join game.library_levels l on l.id = r.level, last_email m
        where l.removed_at is null and r.reported_at > m.at and r.reported_at < now() - interval '36 hours'),
    'recordsFit', pg_catalog.pg_total_relation_size('game.play_records') < 250 * 1048576);
$$;
revoke execute on function public.server_health() from public, anon, authenticated;
grant execute on function public.server_health() to anon, authenticated;

-- A record's size as jsonb text. Older rows have none and count as 0
alter table game.play_records add column bytes integer;

-- At most 1 MB a call, and about 5,000 records and 20 MB a day from a sign-in. New sign-ins get round those, so records
-- stop at 300 MB in all: a free project goes read-only at 500 MB, which would take the leaderboards and library with it.
-- Deleted rows leave their space in the file for new ones, so a full table needs `vacuum full` before it reads as smaller
create or replace function public.upload_records(player uuid, records jsonb)
returns jsonb
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  caller uuid := auth.uid();
  entry jsonb;
  record_id uuid;
  record_started timestamptz;
  sent_today bigint;
  bytes_today bigint;
  added integer;
  stored integer := 0;
  duplicates integer := 0;
  skipped integer := 0;
begin
  if caller is null then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  if upload_records.player is null or upload_records.records is null or jsonb_typeof(upload_records.records) <> 'array' then
    raise exception 'A player and an array of records are needed.' using errcode = '22023';
  end if;
  if jsonb_array_length(upload_records.records) > 100 then
    raise exception 'At most 100 records at a time.' using errcode = '22023';
  end if;
  if octet_length(upload_records.records::text) > 1048576 then
    raise exception 'At most 1 MB of records at a time.' using errcode = '22023';
  end if;
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(upload_records.player::text, 0));
  if game.is_deleted(upload_records.player) then
    return jsonb_build_object('stored', 0, 'playerDeleted', true);
  end if;

  -- PT429 reaches the game as a 429, which keeps the records on the phone to send later
  select count(*), coalesce(sum(r.bytes), 0) into sent_today, bytes_today
    from game.play_records r where r.auth_user = caller and r.received_at > now() - interval '1 day';
  if sent_today >= 5000 or bytes_today >= 20 * 1048576 then
    raise exception 'Too many records today.' using errcode = 'PT429';
  end if;
  if pg_catalog.pg_total_relation_size('game.play_records') >= 300 * 1048576 then
    raise exception 'No room for more records.' using errcode = 'PT429';
  end if;

  insert into game.players (id) values (upload_records.player)
    on conflict (id) do update set last_seen = now();
  for entry in select value from jsonb_array_elements(upload_records.records) loop
    begin
      if jsonb_typeof(entry) <> 'object'
          or (entry->>'player') is distinct from upload_records.player::text
          or coalesce((entry->>'consent')::integer, 0) < 1
          or octet_length(entry::text) > 131072 then
        skipped := skipped + 1;
        continue;
      end if;
      record_id := (entry->>'id')::uuid;
      record_started := (entry->>'started')::timestamptz;
      if record_id is null or record_started is null then
        skipped := skipped + 1;
        continue;
      end if;
      insert into game.play_records (id, player, started, record, auth_user, bytes)
        values (record_id, upload_records.player, record_started, entry, caller, octet_length(entry::text))
        on conflict (id) do nothing;
      get diagnostics added = row_count;
      if added = 1 then
        stored := stored + 1;
      else
        duplicates := duplicates + 1;
      end if;
    exception when others then
      skipped := skipped + 1;
    end;
  end loop;
  return jsonb_build_object('stored', stored, 'duplicates', duplicates, 'skipped', skipped);
end;
$$;
revoke execute on function public.upload_records(uuid, jsonb) from public, anon, authenticated;
grant execute on function public.upload_records(uuid, jsonb) to authenticated;

-- As LibraryNames on the phone, now with the same list of characters that draw nothing: they're taken out before the
-- patterns, and a name of nothing else is refused. The length counts as it did, so joined emoji still pass
create or replace function game.library_name_refused(name text)
returns boolean
language sql
immutable
set search_path = ''
as $$
  select char_length(regexp_replace(library_name_refused.name, '[\u200D\uFE0F\u20E3\U0001F3FB-\U0001F3FF\U000E0020-\U000E007F]', '', 'g')) > 32
    or s.shown !~ '[^[:space:]\u0085\u00A0\u1680\u2028\u2029]'
    or s.shown ~*
      '@|://|www\.|[[:alnum:]]\.[[:alpha:]]{2,}|\d([\s().+-]*\d){6}|\y(snapchat|instagram|insta|whatsapp|telegram|discord|tiktok|kik)\y'
  from (select regexp_replace(normalize(library_name_refused.name, NFKC),
    '[\u00AD\u034F\u061C\u115F\u1160\u17B4\u17B5\u180B-\u180F\u200B-\u200F\u202A-\u202E\u2060-\u206F\u2800\u3164\uFE00-\uFE0F\uFEFF\uFFA0\uFFF9-\uFFFB\U000E0000-\U000E0FFF]',
    '', 'g') as shown) s;
$$;
revoke execute on function game.library_name_refused(text) from public, anon, authenticated;

-- Three sign-ins still hide a level, but not in the week after the developer kept it unless it has changed since: Keep
-- deletes its reports, so the same three could hide it again at once. The daily email lists new reports either way. A
-- sign-in's reports past 20 a day are dropped. Otherwise as in 20261121130000_library_distinct_reporters.sql
create or replace function public.library_report(player uuid, level uuid, reason text)
returns jsonb
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  caller uuid := auth.uid();
  author uuid;
  removed timestamptz;
begin
  if caller is null then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  if library_report.player is null or library_report.level is null or library_report.reason is null
      or library_report.reason not in ('name', 'picture', 'other') then
    raise exception 'A player, a level and a reason (name, picture or other) are needed.' using errcode = '22023';
  end if;
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(library_report.player::text, 0));
  if game.is_deleted(library_report.player) then
    return jsonb_build_object('reported', false);
  end if;
  select l.player, l.removed_at into author, removed from game.library_levels l where l.id = library_report.level;
  if not found or removed is not null or author = library_report.player then
    return jsonb_build_object('reported', false);
  end if;
  if (select count(*) from game.library_reports r where r.auth_user = caller and r.reported_at > now() - interval '1 day') >= 20 then
    return jsonb_build_object('reported', false);
  end if;

  insert into game.players (id) values (library_report.player)
    on conflict (id) do update set last_seen = now();
  insert into game.library_reports (level, player, reason, auth_user)
    values (library_report.level, library_report.player, library_report.reason, caller)
    on conflict (level, player) do nothing;
  if (select count(distinct r.auth_user) from game.library_reports r where r.level = library_report.level) >= 3 then
    update game.library_levels l set hidden_at = now()
      where l.id = library_report.level and l.hidden_at is null
        and (l.reviewed_at is null or l.updated_at > l.reviewed_at or l.reviewed_at < now() - interval '7 days');
  end if;
  return jsonb_build_object('reported', true);
end;
$$;
revoke execute on function public.library_report(uuid, uuid, text) from public, anon, authenticated;
grant execute on function public.library_report(uuid, uuid, text) to authenticated;
