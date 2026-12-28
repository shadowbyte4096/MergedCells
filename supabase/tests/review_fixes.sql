-- Checks the code review's fixes (supabase/migrations/20261228180000_review_fixes.sql) on the live project, in one
-- transaction that rolls back, so nothing is kept or sent. Exit 1 lists the failed checks; otherwise the result reads
-- "<N> checks passed".
--   supabase db query --remote --yes --file supabase/tests/review_fixes.sql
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
create function pg_temp.report_by_three(level uuid) returns void language plpgsql as $$
begin
  for i in 1..3 loop
    perform pg_temp.sign_in(gen_random_uuid());
    perform public.library_report(gen_random_uuid(), report_by_three.level, 'name');
  end loop;
end;
$$;
create function pg_temp.hidden(level uuid) returns boolean language sql as $$
  select l.hidden_at is not null from game.library_levels l where l.id = $1
$$;

do $$
declare
  base constant text := 'https://example.test/functions/v1/library-reports';
  author uuid := gen_random_uuid();
  author_sign_in uuid := gen_random_uuid();
  sender uuid := gen_random_uuid();
  sender_sign_in uuid := gen_random_uuid();
  a uuid := gen_random_uuid();
  extra uuid;
  n text;
  link text;
  page text;
  mail uuid;
  reply jsonb;
  refused text;
begin
  -- The real report emails, which come back with the rollback
  delete from game.report_emails;
  insert into game.report_emails (prepared_at, sent_at) values (now() - interval '1 second', now());

  foreach n in array array['dis' || U&'\200B' || 'cord x', 'bit' || U&'\00AD' || '.ly', U&'\3164\3164', U&'\+0E0041\+0E0042', U&'\2800'] loop
    perform pg_temp.check('refused: hidden characters ' || quote_literal(n), game.library_name_refused(n));
  end loop;
  foreach n in array array['Ring Road', 'Café 👩‍👩‍👧‍👦', '❤️'] loop
    perform pg_temp.check('allowed: ' || n, not game.library_name_refused(n));
  end loop;

  perform pg_temp.sign_in(author_sign_in);
  perform pg_temp.publish(author, a, 'Review check A');
  update game.library_levels l set updated_at = now() - interval '2 hours' where l.id = a;
  perform pg_temp.report_by_three(a);
  perform pg_temp.check('three sign-ins hide a level', pg_temp.hidden(a));
  update game.report_emails e set prepared_at = now() - interval '1 hour';
  update game.library_reports r set reported_at = now() - interval '1 minute' where r.level = a;
  mail := (game.report_email_prepare(base) ->> 'id')::uuid;
  perform game.report_email_sent(mail);

  link := (select k.code from game.report_links k where k.email = mail and k.level = a and k.action = 'take_down');
  page := game.report_email_ask(link);
  perform pg_temp.check('a link says what it would do',
    page like 'Take down "Review check A" for good?%' and position(a::text in page) > 0 and position('MC1-test' in page) > 0);
  perform pg_temp.check('and changes nothing',
    (select l.removed_at is null from game.library_levels l where l.id = a)
      and (select count(*) from game.library_reports r where r.level = a) = 3);
  perform pg_temp.check('its page has no link to follow and no player ID',
    position('://' in page) = 0 and position(author::text in page) = 0);
  perform pg_temp.check('a made-up link says so', game.report_email_ask(md5(random()::text)) like 'This link no longer works%');

  link := (select k.code from game.report_links k where k.email = mail and k.level = a and k.action = 'keep');
  perform pg_temp.check('the same link still decides', game.report_email_decide(link) like 'Kept %' and not pg_temp.hidden(a));
  perform pg_temp.check('a used link says so', game.report_email_ask(link) like 'This link no longer works%');
  perform pg_temp.report_by_three(a);
  perform pg_temp.check('a level just kept isn''t hidden again', not pg_temp.hidden(a));
  update game.library_levels l set reviewed_at = now() - interval '8 days', updated_at = now() - interval '9 days' where l.id = a;
  perform pg_temp.report_by_three(a);
  perform pg_temp.check('a week later it can be', pg_temp.hidden(a));
  update game.library_levels l set hidden_at = null, reviewed_at = now() - interval '1 hour', updated_at = now() where l.id = a;
  perform pg_temp.report_by_three(a);
  perform pg_temp.check('or at once if it has changed since', pg_temp.hidden(a));

  perform pg_temp.sign_in(sender_sign_in);
  for i in 1..21 loop
    extra := gen_random_uuid();
    insert into game.library_levels (id, player, code, name, layout, rows, columns, par, score, auth_user)
      values (extra, author, 'MC1-test', 'Review check many', substr(md5(extra::text), 1, 16), 5, 5, 3, 50, author_sign_in);
    reply := public.library_report(sender, extra, 'other');
    if i >= 20 then
      perform pg_temp.check('report ' || i || ' of the day', (reply ->> 'reported')::boolean = (i = 20));
    end if;
  end loop;

  delete from game.report_emails;
  insert into game.report_emails (prepared_at, sent_at) values (now() + interval '1 second', now());
  perform pg_temp.check('emails are on time once one covers everything', (public.server_health() ->> 'emailsOnTime')::boolean);
  update game.report_emails e set prepared_at = now() - interval '3 days';
  update game.library_reports r set reported_at = now() - interval '37 hours' where r.level = a;
  perform pg_temp.check('a report 37 hours unsent is late', not (public.server_health() ->> 'emailsOnTime')::boolean);
  delete from game.library_reports r where r.level = a;
  update game.library_levels l set updated_at = now() - interval '37 hours' where l.id = a;
  perform pg_temp.check('so is a level', not (public.server_health() ->> 'emailsOnTime')::boolean);

  reply := public.upload_records(sender, jsonb_build_array(
    jsonb_build_object('id', gen_random_uuid(), 'player', sender, 'consent', 1, 'started', now(), 'pad', repeat('x', 1000))));
  perform pg_temp.check('a record''s size is kept',
    (select r.bytes > 1000 from game.play_records r where r.player = sender));
  update game.play_records r set bytes = 20 * 1048576 where r.player = sender;
  begin
    perform public.upload_records(sender, jsonb_build_array(
      jsonb_build_object('id', gen_random_uuid(), 'player', sender, 'consent', 1, 'started', now())));
  exception when others then
    refused := sqlstate;
  end;
  perform pg_temp.check('a sign-in with 20 MB today is told to wait', refused = 'PT429');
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
