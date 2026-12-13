// Yönetim panelindeki rapor grafikleri (Chart.js). Veri sayfadaki #raporVerisi etiketinden okunur.
(function () {
    const veri = JSON.parse(document.getElementById("raporVerisi").textContent);

    const renk = "#2a68b5";
    const izgara = "#e3e7ee";
    const sayi = new Intl.NumberFormat("tr-TR");
    const para = new Intl.NumberFormat("tr-TR", { style: "currency", currency: "TRY" });
    const yuzde = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 1 });

    Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    Chart.defaults.color = "#5c6670";
    Chart.defaults.maintainAspectRatio = false;
    Chart.defaults.plugins.legend.display = false; // her grafikte tek seri var, adı başlıkta
    Chart.defaults.plugins.tooltip.displayColors = false;
    Chart.defaults.plugins.tooltip.padding = 10;

    const eksen = (ek = {}) => ({ beginAtZero: true, grid: { color: izgara }, border: { display: false }, ...ek });
    const kategoriEkseni = (ek = {}) => ({ grid: { display: false }, border: { color: izgara }, ...ek });

    // Yatay çubukların ucuna değeri yazar
    const ucDegeri = (bicim) => ({
        id: "ucDegeri",
        afterDatasetsDraw(grafik) {
            const { ctx } = grafik;
            ctx.save();
            ctx.fillStyle = "#212529";
            ctx.font = `600 12px ${Chart.defaults.font.family}`;
            ctx.textBaseline = "middle";
            grafik.getDatasetMeta(0).data.forEach((cubuk, i) =>
                ctx.fillText(bicim(grafik.data.datasets[0].data[i]), cubuk.x + 6, cubuk.y));
            ctx.restore();
        }
    });

    function ciz(id, ayar) {
        const tuval = document.getElementById(id);
        if (tuval) new Chart(tuval, ayar); // satış yoksa grafik yerine mesaj gösterilir
    }

    function gunlukGrafik(id, tur, alan, bicim, seri, yEkseni) {
        ciz(id, {
            type: tur,
            data: { labels: veri.gunler.map(g => g.etiket), datasets: [{ data: veri.gunler.map(g => g[alan]), ...seri }] },
            options: {
                interaction: { mode: "index", intersect: false },
                scales: {
                    x: kategoriEkseni({ ticks: { maxRotation: 0, autoSkip: true, autoSkipPadding: 16 } }),
                    y: eksen(yEkseni)
                },
                plugins: {
                    tooltip: {
                        callbacks: {
                            title: ogeler => veri.gunler[ogeler[0].dataIndex].uzun,
                            label: oge => bicim(oge.parsed.y)
                        }
                    }
                }
            }
        });
    }

    function yatayGrafik(id, satirlar, alan, bicim, ipucu, xEkseni) {
        ciz(id, {
            type: "bar",
            data: {
                labels: satirlar.map(s => s.ad),
                datasets: [{ data: satirlar.map(s => s[alan]), backgroundColor: renk, maxBarThickness: 20, borderRadius: 4 }]
            },
            options: {
                indexAxis: "y",
                interaction: { mode: "index", axis: "y", intersect: false },
                layout: { padding: { right: 44 } },
                scales: { x: eksen(xEkseni), y: kategoriEkseni() },
                plugins: { tooltip: { callbacks: { label: oge => ipucu(satirlar[oge.dataIndex]) } } }
            },
            plugins: [ucDegeri(bicim)]
        });
    }

    gunlukGrafik("grafikBilet", "bar", "bilet", d => `${sayi.format(d)} bilet`,
        { backgroundColor: renk, maxBarThickness: 24, borderRadius: 4 },
        { ticks: { precision: 0 } });

    gunlukGrafik("grafikCiro", "line", "ciro", d => para.format(d),
        { borderColor: renk, backgroundColor: "rgba(42, 104, 181, .1)", fill: true, borderWidth: 2, pointRadius: 0, pointHoverRadius: 5, pointBackgroundColor: renk, borderJoinStyle: "round" },
        { ticks: { callback: d => sayi.format(d) } });

    yatayGrafik("grafikGuzergah", veri.guzergahlar, "bilet", d => sayi.format(d),
        g => [`${sayi.format(g.bilet)} bilet`, `Ciro: ${para.format(g.ciro)}`],
        { ticks: { precision: 0 } });

    yatayGrafik("grafikDoluluk", veri.firmalar, "yuzde", d => `%${yuzde.format(d)}`,
        f => [`%${yuzde.format(f.yuzde)} dolu`, `${sayi.format(f.dolu)} / ${sayi.format(f.koltuk)} koltuk, ${sayi.format(f.sefer)} sefer`],
        { max: 100, ticks: { callback: d => `%${d}` } });
})();
