namespace Meadow
{
    /// <summary>
    /// Meadow.fx in compiled form (tools\compile-shaders.sh), with the header that XNA puts in front of an effect,
    /// packed with Deflate and written as Base64. Made from Meadow.fx; do not edit.
    /// </summary>
    static class MeadowShader
    {
        public const string Code =
            "7RptaBzX8b23e3erD+vOlmPLjmyfHSdxIBgVCdPUtu4SyUoNKqiS1ahtwHbtk6Ui6xRZdlzaH6smLS0Ycm5aUplSVqCWctcfhkIrmtR2Q34kIFOHGmKaQmW4FJc0xpS01BB0nZk3u/f2" +
            "JOXifPwo3Jrnm5k3M2/ezNu3M2P/qeHOKy0CngQMVf6VdaWltC3osXjqiCg/No9P+kRgfGU086y5zuufwToNMPoms9/MHJsazY7rtaTw/yrvU1bIxWB0ZSfHM5Pl+Y4qMmjvgW9lgrnj" +
            "VfjRBz2ZzJQ5/9MqMnUwBk6P946eGAnJXasih354/OQ3RjPjUyBe5nFUdblD2cljI7yiz5NW1e3syZ7oyo5lJ02es1XkorQemRjM//ojyDx19EzmFM/jc8OQkYYM+vyp0fHjpi7HKvOq" +
            "Cv2ouz9z9NiIobvDWl133+mxMR/G8zBUwYv6BkZ00OuZZ65i/cgKZx9l5xj4DvCfhbHG1zVw9OTEWCbwc2IFecTjK9BxvT4+731jR8enTun1V9IRraID5Z4cyz5rXisxHiiTNGTQST8w" +
            "8Bsw3jfwRtjnLiMQ+wAeMvAJgM8Z+K8Afs3AFwH+wMBbwJgO40z0ATxm4M8D7Bn4PMDXDbyojAMAz3qA2ww8DfAhAz8OcM7A71jlON6yyn77Ec+/ArR5GC8yfh3gazA67LLco/ZyOXTs" +
            "B4ZcC+Drbc0fMc6m/1uCx4evoB1WqbRU2im6Dj3+RCu+G0LTkAdx4YokxraNtl8Heh4SaZYPnb1CoWCLRpiXwVoTpw63H24TXxo9Npk9lR2eSu7qfyT5xd6B3uTAyNHjmclkV/bkxCgI" +
            "J/fsbt/92J62tt2f29P++Q7U9WUyP+7hlQpGdKO+jb97cx7pUtNTVxcWLh04cfMKRC6NdEV09zGY+wJedwAT3dL8nYB3fvf2wBPZddbLSLeB3vXMD/fnDlzeqy12U9vAvRHctYjnNCxd" +
            "KRyCyRsJy4dzdU7c+zrBFvAXcxE6IQTj8L5G0ZE+DiPvPU38UYCvMX+U564xvwL4HzzyHty/liQdaNOgG9dfabBJuIrkFcEQWc8O1hNI86QY9IYC2iDTK3XmvXrS45AeCXqaQameL02r" +
            "gLdE8008h3CE5qJsyzUPcQX7V+K2h/5APUo0At5NtvIc6Cy6aCvKgpxrgaxkmuYpAq3o4dB8dbzG8VkYbgPrwjUk+Kme/S7FP0lWko9s2tthmouTj+ucoqd4r7yfWeJ1YjTf7McyUcyp" +
            "ciynETdjaZNdea+ZYyHYFz5sVcyp8tw02JRTId4S+V+SjRRHFw6uRNzns4EH4nKe1nAcny9XKoXfa/9KuIKXtLUE7/X3g/f6b1LTGoz3+gbQ/kv3yZogJ0rASJJTmkK0nUSLh2iPEK2O" +
            "7nbMjbphPE+0+4jvHPP9jGiJkOwviLYuRCsQbW2I9luiRUJrvEy05hDfH4m2nmivM43zN1BrCT1WfjBnozzMSBQt+GPDHyk+nUfnEAW2RQV6g1xOJz1GqkXZsU5rKGEpFATJlu/XM5/g" +
            "fl0qpWVf/4EBqYZ6lkrZ4Jw8B8qRFvXPybRI4ovyYzon2h94mV7Ec8bfIvyMLMD4K8pQHGLEh2fmIsdNQfYg+TuOtF6i6ZgMMW2EYy35+34xnLNWjaMRvsKnHT/K6wrLY1A1roXCMrt1" +
            "qJfTp85+3Fg2ir7+gYOVtYWo+PabtKVSv+jqPXhol6g9mL61t/85xZkj/nozM2/Q78T+fzF+k36fvPmXVFj0TmqpNCZ6hnq76snXiYQ08uIWo57UsUgHaWasIofeZNBt4m0LdMWMvNsO" +
            "dPUFuhTXaj7cWlFHV/LeZ5yNnR/RRuR9cJmNiRCvbfA+tEyvWFXvw4a9CX2n9Jn2Nhq8SYPXId7y3nD+AUMuYfCijjvwxOHBryXmgBsgB5yb2H/52MNn0vpKS1POuBHoVxd6Oy/MzKQw" +
            "v4TfTqS3AL1//ued316/u3N+a+TS9959k+ibgP7c3R2dmJe+HX8j/Xb84BWkbwZ6e/tvOq8uPJoeHv5lani4h/TfD/QLM5tQB+SxjTB69yO9Fei7fz+SwlwU7a5/64F9SN8C9BdePb0P" +
            "9YMM5rKXkb6V9Mz8AfPb/+x6OrW//i2yZxut+2LqwsxXUy+8+u/O4eG/Ez2p90X6F+C3kM/vRfp2oO/Nz6d+8swtmCvR2kjfQfwLl9AvuLafIwsjR66nvNHPlzHf8ekS8pt4zuBf9Hlk" +
            "AEvkZ1gBf2zRz3s2Ug5b4nypyV0jjsCn50hO56QW5chN4tZshHFJuV/R9XNWyH8pb4wZOWvUgMt8woX3gfWs5XxaBPk04hvF4KwIcl57URAt7zUaudwOkIkEudyM2yJ0vqltew/GLVcZ" +
            "tjaL4qzObzUO77+3CXJ2nX9rWng+D/Ml70HKqxXtD2GLa4AI70cBfSPXA5JiMOii3so9b4b1HMKx5ngP8Ltsr9bdLPJsn8bD9mlaeH65fX6NgDZthTy/vB8B+G0P83ddG2AOfhfqmxsc" +
            "B79u6GabbaxNsH7heNoERw1Y1zUOwfcH+9dzcB/OtoLtDYEupOU9Le+Qbr9+QVgF56gFfvPnNoAvyvN5mvft1PzdBl4k/0vyQ5O7jesY3KMlXoPzexfsK3K9hPES7no+O4p8VSQ+M/aK" +
            "3pnbxhrdNJDHEhGAr2PdkRPiHaMu1P7SPIpqQOA5z7UPnBvHRZ/Usd+g3nIdsKuOz4hFe/RxRXg0wG3CY8KvqZoAz8H7mJvdSbp1PB2aW0e861hWkP+LEC+NW+T/otvIfrJhz1AXuVvE" +
            "TW+LeJf8aMN7CXOuficd+KWzN418DUZN1wp+j9J9o3GfH/n0/OCs9odNNbIget7Vdkiyoy6wSxFeD7hj2C1p30GN6UYNOMJ8CCe5tvNx9LXi+wH8Mb1DvMN3THxR1+ZF9rl/pwzSMGvL" +
            "Shxjbtb9Su/Z88/ABoCxFRXhOKD8BrDD94vG894GsDXCMuF1fby0ih16XvH59dfYDDrtoJ8xCL4Qs0lYNyzj3w8xwtfyOwGZDK2REHOsowH2OQd7ynP9rWlSzIHePPYagrtvG+23lNM9" +
            "ghj49f3gbtS252no+CkjfmqZb5P8TTD7J+b8dliraZU6v5X3qoSzqHk1jt+37WCzpN4F3fPwvfNhZ9Hiul6s0K+jXiD16zqCeu0l7tcpo66HS0B0G73sPv43nAmjh+eyzqBHv0KdUvl8" +
            "1v0+uUq/T63S77NW6ffZq/T7Ih/a74sZ/T4/l1EQ09g99/7kCr0/+SG9P7lC70/eQ+9PVvT+dCt7ee9PVeiUFb0/9TF7f5bR+7Pusfdnr9D70/21cO/Pusfen6zS+1PBu617f4ptlkb/" +
            "j7+9Qf9P8vchQvdUPvCVmXtJ+kaF54ycK+j/lXn1NwLOuN/Hpf4f4uW7kc4U3/MBfl6wj7B/iXky07UPHAfkS17lXVLrEdZ6hLUeYa1HWOsR1nqEtR5hrUdY6xHWeoS1HmGtR1jrEdZ6" +
            "hLUe4f9XjxDr+bhY/f+X/g8=";
    }
}
