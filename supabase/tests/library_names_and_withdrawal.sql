-- Checks refused names, the daily email's new levels, and taking a yes back
-- (supabase/migrations/20261220200000_library_names_and_withdrawal.sql) on the live project, in one transaction that rolls
-- back, so nothing is kept or sent. Exit 1 lists the failed checks; otherwise the result reads "<N> checks passed".
--   supabase db query --remote --yes --file supabase/tests/library_names_and_withdrawal.sql
begin;
set local lock_timeout = '5s';

create temp table checks (n serial, name text, ok boolean);
create function pg_temp.check(text, boolean) returns void language sql as $$
  insert into checks (name, ok) values ($1, coalesce($2, false))
$$;
create function pg_temp.sign_in(uuid) returns void language sql as $$
  select set_config('request.jwt.claims', json_build_object('sub', $1, 'role', 'authenticated')::text, true),
         set_config('request.jwt.claim.sub', $1::text, true)
$$;
create function pg_temp.publish(player uuid, level uuid, name text) returns text language sql as $$
  select public.library_publish(player, level, 'MC1-test', name, substr(md5(level::text), 1, 16), 5, 5, 3, 50) ->> 'outcome'
$$;
delete from game.report_emails;

do $$
declare
  base constant text := 'https://example.test/functions/v1/library-reports';
  author uuid := gen_random_uuid();
  author_sign_in uuid := gen_random_uuid();
  reader uuid := gen_random_uuid();
  reader_sign_in uuid := gen_random_uuid();
  a uuid := gen_random_uuid();
  b uuid := gen_random_uuid();
  n text;
  mail jsonb;
  link text;
  test_level integer;
  test_layout text;
  test_par integer;
begin
  foreach n in array array['Ring Road', 'Level 1.5', 'No. 10', '1234', 'Snap Shut', 'Discordant', 'Café 👩‍👩‍👧‍👦'] loop
    perform pg_temp.check('allowed: ' || n, not game.library_name_refused(n));
  end loop;
  foreach n in array array['bit.ly/a1', 'discord.gg/abc', 'www.x', 'http://x', 'me@x', '@zac123', '07700900123', '07700 900 123',
                           'insta zac123', 'TikTok zac', 'ｂｉｔ．ｌｙ', repeat('a', 33)] loop
    perform pg_temp.check('refused: ' || n, game.library_name_refused(n));
  end loop;
  perform pg_temp.check('no live level has a refused name',
    not exists (select 1 from game.library_levels l where l.name is not null and game.library_name_refused(l.name)));

  perform pg_temp.sign_in(author_sign_in);
  perform pg_temp.check('a refused name isn''t published', pg_temp.publish(author, a, 'bit.ly/a1') = 'name');
  perform pg_temp.check('an ordinary one is', pg_temp.publish(author, a, 'Names check A') = 'published');
  perform pg_temp.check('nor is a rename to a refused one', pg_temp.publish(author, a, '@zac123') = 'name');
  perform pg_temp.publish(author, b, 'Names check B');

  insert into game.report_emails (prepared_at, sent_at) values (now() - interval '1 second', now());
  mail := game.report_email_prepare(base);
  perform pg_temp.check('new levels give an email', mail is not null);
  perform pg_temp.check('its subject says so', mail ->> 'subject' = 'Merged Cells: 2 new or changed');
  perform pg_temp.check('it has their names', position('Names check A' in mail ->> 'text') > 0 and position('Names check B' in mail ->> 'html') > 0);
  perform pg_temp.check('and not their codes', position('MC1-' in mail ->> 'text') = 0 and position('MC1-' in mail ->> 'html') = 0);
  perform pg_temp.check('or who made them', position(author::text in mail ->> 'html') = 0);
  link := (select k.code from game.report_links k where k.email = (mail ->> 'id')::uuid and k.level = b);
  perform game.report_email_sent((mail ->> 'id')::uuid);
  perform pg_temp.check('the link takes one down', game.report_email_decide(link) = 'Took down "Names check B" for good.');
  perform pg_temp.check('nothing new then gives no email', game.report_email_prepare(base) is null);

  perform pg_temp.sign_in(reader_sign_in);
  perform public.library_finish(reader, a);
  perform public.library_like(reader, a, true);
  perform public.library_block(reader, a);
  select l.id, l.layout, l.par into test_level, test_layout, test_par from game.levels l order by l.id limit 1;
  perform public.submit_scores(reader, jsonb_build_array(jsonb_build_object('level', test_level, 'layout', test_layout, 'moves', test_par)));
  perform public.upload_records(reader, jsonb_build_array(
    jsonb_build_object('id', gen_random_uuid(), 'player', reader, 'consent', 1, 'started', now())));

  perform public.withdraw(reader, 'playData');
  perform pg_temp.check('play data goes', not exists (select 1 from game.play_records r where r.player = reader));
  perform pg_temp.check('and only play data', exists (select 1 from game.scores s where s.player = reader)
    and exists (select 1 from game.library_likes k where k.player = reader));
  perform public.withdraw(reader, 'leaderboards');
  perform pg_temp.check('scores go', not exists (select 1 from game.scores s where s.player = reader));
  perform public.withdraw(reader, 'library');
  perform pg_temp.check('finishes, likes and blocks go', not exists (select 1 from game.library_finishes f where f.player = reader)
    and not exists (select 1 from game.library_likes k where k.player = reader)
    and not exists (select 1 from game.library_blocks x where x.player = reader));
  perform pg_temp.check('then the empty player does', not exists (select 1 from game.players p where p.id = reader));

  insert into game.library_levels (id, player, code, name, layout, rows, columns, par, score, auth_user, hidden_at)
    values (gen_random_uuid(), author, 'MC1-test', 'Names check hidden', 'abcdefabcdef0001', 5, 5, 3, 50, author_sign_in, now());
  insert into game.stopped_publishers (player) values (author);
  perform public.withdraw(author, 'library');
  perform pg_temp.check('published levels go', not exists (select 1 from game.library_levels l where l.id = a));
  perform pg_temp.check('a hidden one leaves its placeholder',
    (select bool_and(l.removed_at is not null and l.name is null) from game.library_levels l where l.player = author));
  perform pg_temp.check('a stopped player stays stopped', exists (select 1 from game.stopped_publishers x where x.player = author));
  perform pg_temp.check('no others'' levels go', exists (select 1 from game.library_levels l where l.player <> author and l.removed_at is null));
end;
$$;

do $$
begin
  if exists (select 1 from checks where not ok) then
    raise exception 'FAIL: %', (select string_agg(name, '; ' order by n) from checks where not ok);
  end if;
end;
$$;

select count(*) || ' checks passed' as result from checks;
rollback;
