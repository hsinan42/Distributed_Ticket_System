import { useState, type FormEvent } from "react";
import { api } from "../api/client";
import { Icon } from "../components/Icon";
import { Poster } from "../components/Poster";
import { ErrorState, Loading } from "../components/Status";
import { formatDate, formatMoney, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";

export function AdminPage() {
  const data = useAsync(
    (signal) => Promise.all([api.movies(signal), api.halls(signal), api.showtimes(undefined, signal)]),
    [],
  );
  const [message, setMessage] = useState<{ ok: boolean; text: string }>();
  const [busy, setBusy] = useState(false);
  const [operation, setOperation] = useState<"showtime" | "movie">("showtime");
  const [limit, setLimit] = useState(8);

  if (data.loading) return <Loading />;
  if (data.error || !data.data) return <ErrorState error={data.error!} onRetry={data.reload} />;

  const [movies, halls, showtimes] = data.data;
  const byMovieId = new Map(movies.map((movie) => [movie.id, movie]));

  async function run(action: () => Promise<unknown>, success: string, form?: HTMLFormElement) {
    if (busy) return;
    setBusy(true);
    setMessage(undefined);
    try {
      await action();
      form?.reset();
      setMessage({ ok: true, text: success });
      data.reload();
    } catch (error) {
      setMessage({ ok: false, text: (error as Error).message });
    } finally {
      setBusy(false);
    }
  }

  function addShowtime(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const element = event.currentTarget;
    const form = new FormData(element);

    run(
      () => api.createShowtime({
        movieId: String(form.get("movieId")),
        hallId: String(form.get("hallId")),
        // The input has no zone; the cinema runs on Turkey time (UTC+3).
        startsAt: `${form.get("startsAt")}:00+03:00`,
        basePrice: Number(form.get("basePrice")),
      }),
      "Seans eklendi.",
      element,
    );
  }

  function addMovie(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const element = event.currentTarget;
    const form = new FormData(element);
    const text = (name: string) => String(form.get(name) ?? "").trim();

    run(
      () => api.createMovie({
        title: text("title"),
        description: text("description"),
        genre: text("genre"),
        director: text("director"),
        durationMinutes: Number(form.get("durationMinutes")),
        releaseYear: Number(form.get("releaseYear")),
        ageRating: text("ageRating"),
        primaryColor: text("primaryColor"),
        secondaryColor: text("secondaryColor"),
        posterUrl: text("posterUrl") || null,
      }),
      "Film eklendi.",
      element,
    );
  }

  return (
    <div className="container admin-page">
      <header className="page-head">
        <h1>Sinema yönetim merkezi</h1>
        <p className="muted">Seans takvimini ve film kataloğunu yönetin.</p>
      </header>
      <dl className="admin-metrics">
        <div><dt><Icon name="calendar" /> Yaklaşan seans</dt><dd>{showtimes.length}</dd></div>
        <div><dt><Icon name="film" /> Katalogdaki film</dt><dd>{movies.length}</dd></div>
        <div><dt><Icon name="grid" /> Salon</dt><dd>{halls.length}</dd></div>
      </dl>
      {message && <p className={message.ok ? "notice" : "alert"} role="status">{message.text}</p>}

      <div className="admin">
        <section className="admin__operations" aria-labelledby="operations-title">
          <h2 id="operations-title">Hızlı işlemler</h2>
          <div className="tabs" role="group" aria-label="Yönetim işlemi">
            <button type="button" aria-pressed={operation === "showtime"} onClick={() => setOperation("showtime")}>Yeni seans</button>
            <button type="button" aria-pressed={operation === "movie"} onClick={() => setOperation("movie")}>Yeni film</button>
          </div>
          <form className="panel" hidden={operation !== "showtime"} onSubmit={addShowtime}>
            <label className="field">Film
              <select name="movieId" required>{movies.map((m) => <option key={m.id} value={m.id}>{m.title}</option>)}</select>
            </label>
            <label className="field">Salon
              <select name="hallId" required>{halls.map((h) => <option key={h.id} value={h.id}>{h.name} · {h.format} · {h.capacity} koltuk</option>)}</select>
            </label>
            <label className="field">Başlangıç (Türkiye saati)<input name="startsAt" type="datetime-local" required /></label>
            <label className="field">Taban fiyat (TL)<input name="basePrice" type="number" min={1} max={100000} step="0.01" defaultValue={190} required /></label>
            {movies.length === 0 && <p className="notice">Seans açmadan önce bir film ekleyin.</p>}
            {halls.length === 0 && <p className="notice">Seans açmak için katalogda bir salon bulunmalı.</p>}
            <button className="button button--wide" disabled={busy || movies.length === 0 || halls.length === 0}>Seansı ekle</button>
          </form>

          <form className="panel" hidden={operation !== "movie"} onSubmit={addMovie}>
            <label className="field">Ad<input name="title" maxLength={200} required /></label>
            <label className="field">Açıklama<textarea name="description" rows={3} maxLength={2000} required /></label>
            <div className="field-row">
              <label className="field">Tür<input name="genre" maxLength={80} required /></label>
              <label className="field">Yönetmen<input name="director" maxLength={120} required /></label>
            </div>
            <div className="field-row">
              <label className="field">Süre (dk)<input name="durationMinutes" type="number" min={1} max={600} required /></label>
              <label className="field">Yıl<input name="releaseYear" type="number" min={1888} max={2100} defaultValue={new Date().getFullYear()} required /></label>
              <label className="field">Yaş<input name="ageRating" maxLength={10} defaultValue="13+" required /></label>
            </div>
            <div className="field-row">
              <label className="field">Ana renk<input name="primaryColor" type="color" defaultValue="#1b2a6b" /></label>
              <label className="field">Vurgu rengi<input name="secondaryColor" type="color" defaultValue="#41d1ff" /></label>
            </div>
            <label className="field">Afiş adresi (isteğe bağlı)<input name="posterUrl" type="url" maxLength={500} /></label>
            <button className="button button--wide" disabled={busy}>Filmi ekle</button>
          </form>
        </section>

        <section aria-labelledby="admin-showtimes">
          <h2 id="admin-showtimes">Yaklaşan seanslar</h2>
          {showtimes.length === 0 && <p className="notice">Yaklaşan seans bulunmuyor.</p>}
          <ul className="admin-showtimes">
            {showtimes.slice(0, limit).map((showtime) => {
              const movie = byMovieId.get(showtime.movieId);
              return (
                <li key={showtime.id}>
                  {movie && <Poster movie={movie} />}
                  <div>
                    <span className="eyebrow">{showtime.hallName} · {showtime.hallFormat}</span>
                    <h3>{showtime.movieTitle}</h3>
                    <p className="muted">{formatDate(showtime.startsAt)} · {formatTime(showtime.startsAt)} · {formatMoney(showtime.minPrice)}</p>
                  </div>
                  <button
                    type="button"
                    className="button button--danger button--small"
                    disabled={busy}
                    aria-label={`${showtime.movieTitle} ${formatTime(showtime.startsAt)} seansını iptal et`}
                    onClick={() => {
                      if (window.confirm(`${showtime.movieTitle} · ${formatDate(showtime.startsAt)} · ${formatTime(showtime.startsAt)} seansı iptal edilsin mi?`))
                        run(() => api.cancelShowtime(showtime.id), "Seans iptal edildi.");
                    }}
                  >
                    İptal et
                  </button>
                </li>
              );
            })}
          </ul>
          {showtimes.length > limit && <button type="button" className="button button--ghost button--wide" onClick={() => setLimit(limit + 8)}>Daha fazla seans göster</button>}
        </section>
      </div>
    </div>
  );
}
