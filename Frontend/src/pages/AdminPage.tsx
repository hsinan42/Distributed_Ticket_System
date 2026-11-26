import { useState, type FormEvent } from "react";
import { api } from "../api/client";
import { ErrorState, Loading } from "../components/Status";
import { formatDate, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";

export function AdminPage() {
  const data = useAsync(
    (signal) => Promise.all([api.movies(signal), api.halls(signal), api.showtimes(undefined, signal)]),
    [],
  );
  const [message, setMessage] = useState<{ ok: boolean; text: string }>();
  const [busy, setBusy] = useState(false);

  if (data.loading) return <Loading />;
  if (data.error || !data.data) return <ErrorState error={data.error!} onRetry={data.reload} />;

  const [movies, halls, showtimes] = data.data;

  async function run(action: () => Promise<unknown>, success: string, form?: HTMLFormElement) {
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
    <div className="container">
      <h1>Yönetim</h1>
      {message && <p className={message.ok ? "notice" : "alert"} role="status">{message.text}</p>}

      <div className="admin">
        <form className="panel" onSubmit={addShowtime}>
          <h2>Yeni seans</h2>
          <label className="field">Film
            <select name="movieId" required>{movies.map((m) => <option key={m.id} value={m.id}>{m.title}</option>)}</select>
          </label>
          <label className="field">Salon
            <select name="hallId" required>{halls.map((h) => <option key={h.id} value={h.id}>{h.name} · {h.format} · {h.capacity} koltuk</option>)}</select>
          </label>
          <label className="field">Başlangıç (Türkiye saati)<input name="startsAt" type="datetime-local" required /></label>
          <label className="field">Taban fiyat (TL)<input name="basePrice" type="number" min={1} max={100000} step="0.01" defaultValue={190} required /></label>
          <button className="button button--wide" disabled={busy}>Seansı ekle</button>
        </form>

        <form className="panel" onSubmit={addMovie}>
          <h2>Yeni film</h2>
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
      </div>

      <h2>Yaklaşan seanslar</h2>
      <div className="table-wrap">
        <table>
          <thead><tr><th>Tarih</th><th>Saat</th><th>Film</th><th>Salon</th><th /></tr></thead>
          <tbody>
            {showtimes.slice(0, 40).map((showtime) => (
              <tr key={showtime.id}>
                <td>{formatDate(showtime.startsAt)}</td>
                <td>{formatTime(showtime.startsAt)}</td>
                <td>{showtime.movieTitle}</td>
                <td>{showtime.hallName}</td>
                <td>
                  <button
                    className="button button--ghost button--small"
                    disabled={busy}
                    onClick={() => {
                      if (window.confirm(`${showtime.movieTitle} ${formatTime(showtime.startsAt)} seansı iptal edilsin mi?`))
                        run(() => api.cancelShowtime(showtime.id), "Seans iptal edildi.");
                    }}
                  >
                    İptal et
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
